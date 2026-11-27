using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Implementations;
using MotoRent.Web.ViewModels.Admin;

namespace MotoRent.Tests;

public class PaymentConcurrencyRegressionTests
{
    private static readonly IOptions<RentalPolicyOptions> Policy = Options.Create(new RentalPolicyOptions());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentDepositSpending_OnlyOneCanSpendTheSameBalance(bool secondUsesOffset)
    {
        await WithSqlDatabaseAsync(async (connection, orderId, adminId) =>
        {
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var calls = Enumerable.Range(0, 2).Select(async index =>
            {
                await using var db = Open(connection);
                await start.Task;
                return await new PaymentService(db, Policy).AddPaymentAsync(orderId, adminId, new CreatePaymentVm
                {
                    Amount = 2_000_000,
                    PaymentType = index == 1 && secondUsesOffset ? PaymentType.Surcharge : PaymentType.DepositRefund,
                    PaymentMethod = index == 1 && secondUsesOffset ? PaymentMethod.DepositOffset : PaymentMethod.Cash
                });
            }).ToArray();

            start.SetResult();
            var results = await Task.WhenAll(calls);
            Assert.Single(results, result => result.Success);
            Assert.Single(results, result => result.ErrorCode == "INSUFFICIENT_DEPOSIT");

            await using var verify = Open(connection);
            var summary = await new PaymentService(verify, Policy).GetOrderFinancialSummaryAsync(orderId);
            Assert.Equal(2_000_000m, summary.DepositCollected);
            Assert.Equal(2_000_000m, summary.DepositRefunded + summary.DepositOffsetAmount);
            Assert.Equal(0m, summary.DepositHeld);
            Assert.Equal(2, await verify.Payments.CountAsync());
        });
    }

    [Fact]
    public async Task RefundRacingSettlement_DoesNotRefundOrOffsetTheDepositTwice()
    {
        await WithSqlDatabaseAsync(async (connection, orderId, adminId) =>
        {
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var refund = Task.Run(async () =>
            {
                await using var db = Open(connection);
                await start.Task;
                return await new PaymentService(db, Policy).AddPaymentAsync(orderId, adminId, new CreatePaymentVm
                {
                    Amount = 2_000_000,
                    PaymentType = PaymentType.DepositRefund,
                    PaymentMethod = PaymentMethod.Cash
                });
            });
            var settle = Task.Run(async () =>
            {
                await using var db = Open(connection);
                await start.Task;
                return await new BookingService(db, new PaymentService(db, Policy), Policy)
                    .RecordReturnAndSettleAsync(orderId, adminId, new HandoverReturnVm
                    {
                        ReturnActualAt = VietnamTime.Now,
                        VehicleCondition = "Nguyên vẹn",
                        ConfirmIrreversible = true,
                        UseDepositOffset = true
                    });
            });
            start.SetResult();
            await Task.WhenAll(refund, settle);

            Assert.True(settle.Result.Success, settle.Result.Message);
            Assert.True(refund.Result.Success || refund.Result.ErrorCode == "INSUFFICIENT_DEPOSIT", refund.Result.Message);
            await using var verify = Open(connection);
            var summary = await new PaymentService(verify, Policy).GetOrderFinancialSummaryAsync(orderId);
            Assert.Equal(2_000_000m, summary.DepositRefunded + summary.DepositOffsetAmount);
            Assert.Equal(0m, summary.DepositHeld);
            Assert.Equal(300_000m, summary.NetRevenue);
            Assert.Equal(RentalOrderStatus.Completed, (await verify.RentalOrders.SingleAsync()).Status);
            Assert.Single(await verify.HandoverRecords.Where(record => record.HandoverType == HandoverType.Return).ToListAsync());
        });
    }

    [Fact]
    public async Task NegativeLegacyDepositBalance_RemainsVisibleAndBlocksFurtherSpending()
    {
        await WithSqlDatabaseAsync(async (connection, orderId, adminId) =>
        {
            await using var db = Open(connection);
            db.Payments.Add(new Payment
            {
                RentalOrderId = orderId, RecordedByAdminId = adminId,
                PaymentType = PaymentType.DepositRefund, Amount = 3_000_000
            });
            await db.SaveChangesAsync();
            var service = new PaymentService(db, Policy);
            Assert.Equal(-1_000_000m, (await service.GetOrderFinancialSummaryAsync(orderId)).DepositHeld);
            var preview = await service.PreviewSettlementAsync(orderId, VietnamTime.Now, 0, true);
            Assert.False(preview.IsValid);
            Assert.Equal("INVALID_DEPOSIT_BALANCE", preview.ErrorCode);
            Assert.Equal(-1_000_000m, preview.DepositCollected);
            Assert.Equal(-1_000_000m, preview.ProjectedDepositHeldAfterSettle);
            Assert.Equal(0m, preview.DepositOffsetAmount);
            var controller = new MotoRent.Web.Areas.Admin.Controllers.OrdersController(
                new BookingService(db, service, Policy), service);
            var action = await controller.PreviewSettlement(orderId, VietnamTime.Now);
            var error = Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(action);
            Assert.Equal("INVALID_DEPOSIT_BALANCE", Assert.IsType<SettlementPreviewVm>(error.Value).ErrorCode);
            foreach (var useOffset in new[] { false, true })
            {
                var result = await service.AddPaymentAsync(orderId, adminId, new CreatePaymentVm
                {
                    Amount = 1,
                    PaymentType = useOffset ? PaymentType.Surcharge : PaymentType.DepositRefund,
                    PaymentMethod = useOffset ? PaymentMethod.DepositOffset : PaymentMethod.Cash
                });
                Assert.False(result.Success);
                Assert.Equal("INVALID_DEPOSIT_BALANCE", result.ErrorCode);
            }
            Assert.Equal(2, await db.Payments.CountAsync());
        });
    }

    [Fact]
    public async Task NegativeLegacyDepositBalance_RemainsVisibleInReportsAndDashboard()
    {
        await WithSqlDatabaseAsync(async (connection, orderId, adminId) =>
        {
            await using var db = Open(connection);
            var now = VietnamTime.Now;
            // Simulate inconsistent historical data; the original deposit is outside the report period.
            var deposit = await db.Payments.SingleAsync();
            deposit.PaidAt = now.AddYears(-1);
            db.Payments.AddRange(
                new Payment
                {
                    RentalOrderId = orderId, RecordedByAdminId = adminId,
                    PaymentType = PaymentType.DepositRefund, PaymentMethod = PaymentMethod.Cash,
                    Amount = 1_800_000, PaidAt = now
                },
                new Payment
                {
                    RentalOrderId = orderId, RecordedByAdminId = adminId,
                    PaymentType = PaymentType.RentalFee, PaymentMethod = PaymentMethod.DepositOffset,
                    Amount = 500_000, PaidAt = now
                });
            await db.SaveChangesAsync();

            var reportService = new ReportService(db, Policy);
            var report = await reportService.GetRevenueReportAsync(new RevenueReportFilterVm
            {
                FromDate = now.Date, ToDate = now.Date, GroupBy = "day"
            });
            var dashboard = await reportService.GetDashboardSummaryAsync();

            Assert.Equal(-300_000m, report.CurrentTotalDepositHeld);
            Assert.Equal(-300_000m, dashboard.TotalDepositHeld);
            Assert.Equal(0m, report.TotalDepositCollected);
            Assert.Equal(1_800_000m, report.TotalDepositRefunded);
            Assert.Equal(500_000m, report.TotalDepositOffset);
            Assert.Equal(500_000m, report.TotalNetRevenue);
            Assert.Equal(500_000m, dashboard.MonthlyNetRevenue);
        });
    }

    [Theory]
    [InlineData("0.5", 3, 0, "INVALID_AMOUNT")]
    [InlineData("1000000001", 3, 0, "INVALID_AMOUNT")]
    [InlineData("1", 99, 0, "INVALID_PAYMENT_TYPE")]
    [InlineData("1", 3, 99, "INVALID_PAYMENT_TYPE")]
    public async Task InvalidPaymentInput_IsRejectedBeforeAnyDatabaseWrite(string amount, int type, int method, string code)
    {
        await using var db = new MotoRentDbContext(new DbContextOptionsBuilder<MotoRentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var result = await new PaymentService(db, Policy).AddPaymentAsync(1, 1, new CreatePaymentVm
        {
            Amount = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture),
            PaymentType = (PaymentType)type,
            PaymentMethod = (PaymentMethod)method
        });
        Assert.False(result.Success);
        Assert.Equal(code, result.ErrorCode);
        Assert.Empty(await db.Payments.ToListAsync());
    }

    private static MotoRentDbContext Open(string connection) => new(
        new DbContextOptionsBuilder<MotoRentDbContext>().UseSqlServer(connection).Options);

    private static async Task WithSqlDatabaseAsync(Func<string, int, int, Task> verify)
    {
        var databaseName = $"MotoRent_Payments_{Guid.NewGuid():N}";
        var connection = $"Server=.\\SQLEXPRESS01;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True";
        try
        {
            int orderId;
            int adminId;
            await using (var db = Open(connection))
            {
                await db.Database.MigrateAsync();
                var admin = new User { FullName = "Admin", Email = "admin@payments.test", PhoneNumber = "0900000001", PasswordHash = "test", Role = UserRole.Admin };
                var customer = new User { FullName = "Customer", Email = "customer@payments.test", PhoneNumber = "0900000002", PasswordHash = "test" };
                var type = new VehicleType { Name = "Xe kiểm thử" };
                var vehicle = new Vehicle
                {
                    VehicleType = type, LicensePlate = "20B1-999.99", Brand = "Honda", ModelName = "Wave", Color = "Đen",
                    ManufactureYear = 2024, DailyPrice = 150_000, DepositAmount = 2_000_000
                };
                var now = VietnamTime.Now;
                var order = new RentalOrder
                {
                    OrderCode = "MR-PAYMENT-TEST", User = customer, Vehicle = vehicle,
                    CreatedAt = now.AddDays(-2), PickupExpectedAt = now.AddDays(-1), ReturnExpectedAt = now.AddDays(1),
                    PickupActualAt = now.AddDays(-1), RentalDays = 2, UnitPriceSnapshot = 150_000,
                    ExpectedRentalAmount = 300_000, RequiredDeposit = 2_000_000, Status = RentalOrderStatus.InProgress
                };
                order.Payments.Add(new Payment { RecordedByAdmin = admin, PaymentType = PaymentType.Deposit, Amount = 2_000_000 });
                db.RentalOrders.Add(order);
                await db.SaveChangesAsync();
                orderId = order.Id;
                adminId = admin.Id;
            }
            await verify(connection, orderId, adminId);
        }
        finally
        {
            await using var cleanup = Open(connection);
            await cleanup.Database.EnsureDeletedAsync();
            Assert.False(await cleanup.Database.CanConnectAsync());
        }
    }
}
