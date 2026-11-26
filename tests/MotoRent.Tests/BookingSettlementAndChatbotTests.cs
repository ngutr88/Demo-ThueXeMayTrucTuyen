using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Data.Seed;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Implementations;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Admin;
using MotoRent.Web.ViewModels.Booking;
using MotoRent.Web.ViewModels.Chat;

namespace MotoRent.Tests;

public class BookingSettlementAndChatbotTests
{
    private sealed class FakeLlmClient : ILlmClient
    {
        private readonly Func<string, string, CancellationToken, Task<string>> _handler;

        public FakeLlmClient(Func<string, string, CancellationToken, Task<string>> handler)
        {
            _handler = handler;
        }

        public Task<string> GenerateReplyAsync(string systemPrompt, string userContent, CancellationToken ct = default)
            => _handler(systemPrompt, userContent, ct);
    }

    private static MotoRentDbContext CreateInMemoryDb()
    {
        var opts = new DbContextOptionsBuilder<MotoRentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new MotoRentDbContext(opts);
    }

    private static (BookingService Booking, PaymentService Payment, ReportService Report) CreateCoreServices(MotoRentDbContext db)
    {
        var policy = Options.Create(new RentalPolicyOptions
        {
            OpenHour = 7,
            CloseHour = 21,
            MinAdvanceBookingMinutes = 30,
            MinRentalDurationMinutes = 60,
            LateReturnGraceMinutes = 30,
            NoShowGraceHours = 2,
            MaxPendingOrdersPerCustomer = 3
        });

        var payment = new PaymentService(db, policy);
        var booking = new BookingService(db, payment, policy);
        var report = new ReportService(db, policy);
        return (booking, payment, report);
    }

    private static async Task<(User Admin, User CustA, User CustB, VehicleType Type, Vehicle V1, Vehicle V2, Vehicle V3, Vehicle V4)> SeedBaselineAsync(MotoRentDbContext db)
    {
        var admin = new User { FullName = "Admin Test", Email = "admin@test.vn", PhoneNumber = "0988000001", PasswordHash = "hash", Role = UserRole.Admin, IsActive = true };
        var custA = new User { FullName = "Khách A", Email = "a@test.vn", PhoneNumber = "0911000001", PasswordHash = "hash", Role = UserRole.Customer, IsActive = true };
        var custB = new User { FullName = "Khách B", Email = "b@test.vn", PhoneNumber = "0911000002", PasswordHash = "hash", Role = UserRole.Customer, IsActive = true };
        var vt = new VehicleType { Name = "Xe tay ga đô thị", DefaultDeposit = 2_000_000m, IsActive = true };

        db.Users.AddRange(admin, custA, custB);
        db.VehicleTypes.Add(vt);
        await db.SaveChangesAsync();

        var v1 = new Vehicle { VehicleTypeId = vt.Id, LicensePlate = "20B1-111.01", Brand = "Honda", ModelName = "Vision 110", ManufactureYear = 2024, Color = "Trắng", DailyPrice = 150_000m, DepositAmount = 2_000_000m, Status = VehicleStatus.Available };
        var v2 = new Vehicle { VehicleTypeId = vt.Id, LicensePlate = "20B1-111.02", Brand = "Honda", ModelName = "Air Blade 125", ManufactureYear = 2024, Color = "Đỏ", DailyPrice = 170_000m, DepositAmount = 2_500_000m, Status = VehicleStatus.Available };
        var v3 = new Vehicle { VehicleTypeId = vt.Id, LicensePlate = "20B1-111.03", Brand = "Honda", ModelName = "Lead 125", ManufactureYear = 2024, Color = "Bạc", DailyPrice = 160_000m, DepositAmount = 2_000_000m, Status = VehicleStatus.Available };
        var v4 = new Vehicle { VehicleTypeId = vt.Id, LicensePlate = "20B1-111.04", Brand = "Yamaha", ModelName = "Grande", ManufactureYear = 2024, Color = "Xanh", DailyPrice = 160_000m, DepositAmount = 2_000_000m, Status = VehicleStatus.Available };

        db.Vehicles.AddRange(v1, v2, v3, v4);
        await db.SaveChangesAsync();

        return (admin, custA, custB, vt, v1, v2, v3, v4);
    }

    [Fact]
    public async Task TC10_TC11_TC12_CheckAvailability_PriceSnapshot_AndMultiplePendingRules()
    {
        await using var db = CreateInMemoryDb();
        var (booking, _, _) = CreateCoreServices(db);
        var (admin, custA, custB, _, v1, v2, v3, v4) = await SeedBaselineAsync(db);
        var today = VietnamTime.Today;

        // TC-10 (1): Ngoài khung giờ mở cửa 07:00-21:00 (22:30) -> INVALID_TIME_RANGE
        var outOfHours = await booking.CheckAvailabilityAsync(
            v1.Id,
            today.AddDays(2).AddHours(22).AddMinutes(30),
            today.AddDays(3).AddHours(10));
        Assert.False(outOfHours.IsValidInput);
        Assert.False(outOfHours.IsAvailable);
        Assert.Equal("INVALID_TIME_RANGE", outOfHours.ErrorCode);

        // TC-10 (2): Có đơn Confirmed giữ lịch -> VEHICLE_SCHEDULE_CONFLICT
        db.RentalOrders.Add(new RentalOrder
        {
            OrderCode = "MR-CONF-0001",
            UserId = custB.Id,
            VehicleId = v2.Id,
            PickupExpectedAt = today.AddDays(2).AddHours(8),
            ReturnExpectedAt = today.AddDays(4).AddHours(8),
            RentalDays = 2,
            UnitPriceSnapshot = v2.DailyPrice,
            ExpectedRentalAmount = v2.DailyPrice * 2,
            RequiredDeposit = v2.DepositAmount,
            Status = RentalOrderStatus.Confirmed
        });
        await db.SaveChangesAsync();

        var conflictCheck = await booking.CheckAvailabilityAsync(
            v2.Id,
            today.AddDays(3).AddHours(9),
            today.AddDays(4).AddHours(17));
        Assert.True(conflictCheck.IsValidInput);
        Assert.False(conflictCheck.IsAvailable);
        Assert.Equal("VEHICLE_SCHEDULE_CONFLICT", conflictCheck.ErrorCode);
        Assert.NotNull(conflictCheck.ConflictWindow);

        // TC-11 & TC-12: Khách A đặt đơn Pending trên v1 (2 ngày x 150.000đ = 300.000đ)
        var pickup = today.AddDays(3).AddHours(8);
        var returnAt = today.AddDays(5).AddHours(8);

        var orderARes = await booking.CreateOrderAsync(custA.Id, new CreateBookingVm
        {
            VehicleId = v1.Id,
            PickupAt = pickup,
            ReturnAt = returnAt,
            CustomerNote = "Đặt thử snapshot giá"
        });
        Assert.True(orderARes.Success);
        int orderAId = orderARes.Data!.Id;

        // Đổi giá xe v1 từ 150.000đ -> 210.000đ, kiểm chứng UnitPriceSnapshot của đơn cũ không đổi (TC-11)
        v1.DailyPrice = 210_000m;
        await db.SaveChangesAsync();

        var savedOrderA = await db.RentalOrders.AsNoTracking().FirstAsync(o => o.Id == orderAId);
        Assert.Equal(150_000m, savedOrderA.UnitPriceSnapshot);
        Assert.Equal(300_000m, savedOrderA.ExpectedRentalAmount);

        // TC-12: Khách B khác hoàn toàn được phép tạo đơn Pending trùng khung giờ trên cùng xe v1 (Pending chưa giữ xe)
        var orderBRes = await booking.CreateOrderAsync(custB.Id, new CreateBookingVm
        {
            VehicleId = v1.Id,
            PickupAt = pickup,
            ReturnAt = returnAt
        });
        Assert.True(orderBRes.Success);
        Assert.Equal(210_000m, orderBRes.Data!.UnitPriceSnapshot);

        // BR-23 (1): Cùng Khách A gửi đúp đơn Pending giao cắt giờ trên cùng v1 -> DUPLICATE_PENDING_ORDER
        var dupSameUser = await booking.CreateOrderAsync(custA.Id, new CreateBookingVm
        {
            VehicleId = v1.Id,
            PickupAt = pickup.AddHours(2),
            ReturnAt = returnAt
        });
        Assert.False(dupSameUser.Success);
        Assert.Equal("DUPLICATE_PENDING_ORDER", dupSameUser.ErrorCode);

        // BR-23 (2): Khách A tạo thêm đơn Pending thứ 2 và thứ 3 thành công, nhưng đơn Pending thứ 4 bị chặn MAX_PENDING_EXCEEDED
        var pending2 = await booking.CreateOrderAsync(custA.Id, new CreateBookingVm
        {
            VehicleId = v3.Id,
            PickupAt = today.AddDays(4).AddHours(9),
            ReturnAt = today.AddDays(5).AddHours(9)
        });
        var pending3 = await booking.CreateOrderAsync(custA.Id, new CreateBookingVm
        {
            VehicleId = v4.Id,
            PickupAt = today.AddDays(4).AddHours(9),
            ReturnAt = today.AddDays(5).AddHours(9)
        });
        Assert.True(pending2.Success);
        Assert.True(pending3.Success);

        var pending4Blocked = await booking.CreateOrderAsync(custA.Id, new CreateBookingVm
        {
            VehicleId = v1.Id,
            PickupAt = today.AddDays(8).AddHours(9),
            ReturnAt = today.AddDays(9).AddHours(9)
        });
        Assert.False(pending4Blocked.Success);
        Assert.Equal("MAX_PENDING_EXCEEDED", pending4Blocked.ErrorCode);
    }

    [Fact]
    public async Task TC13_TC15_TC16_TC17_TC18_Confirm_TouchingBoundary_Cancellations_AndExpirations()
    {
        await using var db = CreateInMemoryDb();
        var (booking, _, _) = CreateCoreServices(db);
        var (admin, custA, custB, _, v1, v2, _, _) = await SeedBaselineAsync(db);
        var today = VietnamTime.Today;
        var now = VietnamTime.Now;

        // TC-13: 2 đơn Pending chồng lịch trên v1 -> Confirm đơn 1 bật HasUnreadCustomerUpdate, Confirm đơn 2 bị chặn SCHEDULE_CONFLICT
        var p1 = await booking.CreateOrderAsync(custA.Id, new CreateBookingVm
        {
            VehicleId = v1.Id,
            PickupAt = today.AddDays(2).AddHours(10),
            ReturnAt = today.AddDays(3).AddHours(10)
        });
        var p2 = await booking.CreateOrderAsync(custB.Id, new CreateBookingVm
        {
            VehicleId = v1.Id,
            PickupAt = today.AddDays(2).AddHours(12),
            ReturnAt = today.AddDays(3).AddHours(15)
        });

        var confirm1 = await booking.ConfirmOrderAsync(p1.Data!.Id, admin.Id);
        Assert.True(confirm1.Success);

        var confirmedOrder1 = await db.RentalOrders.AsNoTracking().FirstAsync(o => o.Id == p1.Data.Id);
        Assert.Equal(RentalOrderStatus.Confirmed, confirmedOrder1.Status);
        Assert.True(confirmedOrder1.HasUnreadCustomerUpdate);

        var confirm2 = await booking.ConfirmOrderAsync(p2.Data!.Id, admin.Id);
        Assert.False(confirm2.Success);
        Assert.Equal("SCHEDULE_CONFLICT", confirm2.ErrorCode);

        // TC-15: Biên nối tiếp nửa mở [10:00 -> 10:00) được phép đặt & xác nhận thành công.
        // Dùng khách A: khách B vẫn có đơn Pending p2 chồng khoảng này (BR-23 cấm đặt lặp).
        var boundaryOrderRes = await booking.CreateOrderAsync(custA.Id, new CreateBookingVm
        {
            VehicleId = v1.Id,
            PickupAt = today.AddDays(3).AddHours(10),
            ReturnAt = today.AddDays(4).AddHours(10)
        });
        Assert.True(boundaryOrderRes.Success, boundaryOrderRes.Message);

        var confirmBoundary = await booking.ConfirmOrderAsync(boundaryOrderRes.Data!.Id, admin.Id);
        Assert.True(confirmBoundary.Success);

        // TC-16: Khách tự hủy đơn Pending -> Cancelled (CustomerSelfCancelled)
        var selfCancelRes = await booking.SelfCancelPendingAsync(p2.Data.Id, custB.Id);
        Assert.True(selfCancelRes.Success);
        var cancelledP2 = await db.RentalOrders.AsNoTracking().FirstAsync(o => o.Id == p2.Data.Id);
        Assert.Equal(RentalOrderStatus.Cancelled, cancelledP2.Status);
        Assert.Equal(CancelSubType.CustomerSelfCancelled, cancelledP2.CancelSubType);

        // TC-17: Đơn Confirmed sát giờ (< 24h) gửi yêu cầu hủy + Admin duyệt -> tăng LateCancelOrNoShowCount
        var nearConfirmed = new RentalOrder
        {
            OrderCode = "MR-NEAR-24H",
            UserId = custA.Id,
            VehicleId = v2.Id,
            PickupExpectedAt = now.AddHours(6),
            ReturnExpectedAt = now.AddHours(30),
            RentalDays = 1,
            UnitPriceSnapshot = v2.DailyPrice,
            ExpectedRentalAmount = v2.DailyPrice,
            RequiredDeposit = v2.DepositAmount,
            Status = RentalOrderStatus.Confirmed
        };
        db.RentalOrders.Add(nearConfirmed);
        await db.SaveChangesAsync();

        var submitCancel = await booking.SubmitCancelRequestAsync(nearConfirmed.Id, custA.Id, "Có lịch họp khẩn cấp");
        Assert.True(submitCancel.Success);

        var processCancel = await booking.ProcessCancelRequestAsync(nearConfirmed.Id, admin.Id, approve: true, "Đồng ý hủy đơn");
        Assert.True(processCancel.Success);

        var updatedNearOrder = await db.RentalOrders.AsNoTracking().FirstAsync(o => o.Id == nearConfirmed.Id);
        var updatedCustA = await db.Users.AsNoTracking().FirstAsync(u => u.Id == custA.Id);
        Assert.Equal(RentalOrderStatus.Cancelled, updatedNearOrder.Status);
        Assert.Equal(CancelSubType.ApprovedCancelRequest, updatedNearOrder.CancelSubType);
        Assert.Equal(1, updatedCustA.LateCancelOrNoShowCount);

        // TC-18: ExpireOverduePendingOrdersAsync & MarkNoShowAsync
        var overduePending = new RentalOrder
        {
            OrderCode = "MR-EXP-PEND",
            UserId = custB.Id,
            VehicleId = v2.Id,
            PickupExpectedAt = now.AddHours(-1),
            ReturnExpectedAt = now.AddHours(23),
            RentalDays = 1,
            UnitPriceSnapshot = v2.DailyPrice,
            ExpectedRentalAmount = v2.DailyPrice,
            RequiredDeposit = v2.DepositAmount,
            Status = RentalOrderStatus.Pending
        };
        var overdueNoShow = new RentalOrder
        {
            OrderCode = "MR-NOSHOW-01",
            UserId = custB.Id,
            VehicleId = v2.Id,
            PickupExpectedAt = now.AddHours(-3), // Quá 2 giờ ân hạn No-show
            ReturnExpectedAt = now.AddHours(21),
            RentalDays = 1,
            UnitPriceSnapshot = v2.DailyPrice,
            ExpectedRentalAmount = v2.DailyPrice,
            RequiredDeposit = v2.DepositAmount,
            Status = RentalOrderStatus.Confirmed
        };
        db.RentalOrders.AddRange(overduePending, overdueNoShow);
        await db.SaveChangesAsync();

        int expiredCount = await booking.ExpireOverduePendingOrdersAsync();
        Assert.Equal(1, expiredCount);

        var reloadedExpired = await db.RentalOrders.AsNoTracking().FirstAsync(o => o.Id == overduePending.Id);
        Assert.Equal(RentalOrderStatus.Cancelled, reloadedExpired.Status);
        Assert.Equal(CancelSubType.ExpiredPending, reloadedExpired.CancelSubType);

        var noShowRes = await booking.MarkNoShowAsync(overdueNoShow.Id, admin.Id);
        Assert.True(noShowRes.Success);

        var reloadedNoShow = await db.RentalOrders.AsNoTracking().FirstAsync(o => o.Id == overdueNoShow.Id);
        var updatedCustB = await db.Users.AsNoTracking().FirstAsync(u => u.Id == custB.Id);
        Assert.Equal(RentalOrderStatus.Cancelled, reloadedNoShow.Status);
        Assert.Equal(CancelSubType.NoShow, reloadedNoShow.CancelSubType);
        Assert.Equal(1, updatedCustB.LateCancelOrNoShowCount);
    }

    [Fact]
    public async Task TC21_TC22_TC23_TC24_FullLifecycle_Handover_DepositOffset_AndRevenueReconciliation()
    {
        await using var db = CreateInMemoryDb();
        var (booking, payment, report) = CreateCoreServices(db);
        var (admin, custA, custB, _, v1, _, _, _) = await SeedBaselineAsync(db);
        var today = VietnamTime.Today;

        // --- Đơn #1: 2 ngày x 150.000đ = 300.000đ, cọc 2.000.000đ, trả đúng hạn thanh toán tiền mặt (TC-21, TC-22) ---
        var order1 = new RentalOrder
        {
            OrderCode = "MR-SETTLE-01",
            UserId = custA.Id,
            VehicleId = v1.Id,
            PickupExpectedAt = today.AddDays(-4).AddHours(9),
            ReturnExpectedAt = today.AddDays(-2).AddHours(9),
            RentalDays = 2,
            UnitPriceSnapshot = 150_000m,
            ExpectedRentalAmount = 300_000m,
            RequiredDeposit = 2_000_000m,
            Status = RentalOrderStatus.Confirmed,
            CreatedAt = today.AddDays(-4)
        };
        db.RentalOrders.Add(order1);
        await db.SaveChangesAsync();

        // TC-21: Giao xe thu cọc 2.000.000đ tiền mặt
        var pickup1Res = await booking.RecordPickupAsync(order1.Id, admin.Id, new HandoverPickupVm
        {
            HandoverAt = order1.PickupExpectedAt,
            OdometerKm = 5_000,
            FuelLevel = "Đầy bình (100%)",
            VehicleCondition = "Xe nguyên vẹn, đủ 02 mũ bảo hiểm + áo mưa.",
            DepositCollected = 2_000_000m,
            PrepaidRentalAmount = 0m,
            PaymentMethod = PaymentMethod.Cash
        });
        Assert.True(pickup1Res.Success);

        var summaryDuringRental1 = await payment.GetOrderFinancialSummaryAsync(order1.Id);
        Assert.Equal(2_000_000m, summaryDuringRental1.DepositHeld);
        Assert.Equal(0m, summaryDuringRental1.NetRevenue);

        // TC-22: Trả xe đúng hạn, thu tiền mặt 300.000đ, hoàn cọc 2.000.000đ (UseDepositOffset = false)
        var return1Res = await booking.RecordReturnAndSettleAsync(order1.Id, admin.Id, new HandoverReturnVm
        {
            ReturnActualAt = order1.ReturnExpectedAt,
            OdometerKm = 5_120,
            FuelLevel = "Đầy bình (100%)",
            VehicleCondition = "Xe nguyên vẹn, sạch đẹp.",
            FinalLateFee = 0m,
            DamageOrOtherFee = 0m,
            UseDepositOffset = false,
            CashPaymentMethod = PaymentMethod.Cash,
            ConfirmIrreversible = true
        });
        Assert.True(return1Res.Success);

        var summaryAfter1 = await payment.GetOrderFinancialSummaryAsync(order1.Id);
        Assert.Equal(300_000m, summaryAfter1.RentalFeeCollected);
        Assert.Equal(2_000_000m, summaryAfter1.DepositRefunded);
        Assert.Equal(0m, summaryAfter1.DepositHeld);
        Assert.Equal(300_000m, summaryAfter1.NetRevenue);

        // --- Đơn #2: 2 ngày (300.000đ), cọc 2.000.000đ, trả trễ 4 giờ (150.000đ) + hư gương (100.000đ), UseDepositOffset = true (TC-23) ---
        var order2 = new RentalOrder
        {
            OrderCode = "MR-SETTLE-02",
            UserId = custB.Id,
            VehicleId = v1.Id,
            PickupExpectedAt = today.AddDays(-2).AddHours(10),
            ReturnExpectedAt = today.AddHours(10),
            RentalDays = 2,
            UnitPriceSnapshot = 150_000m,
            ExpectedRentalAmount = 300_000m,
            RequiredDeposit = 2_000_000m,
            Status = RentalOrderStatus.Confirmed,
            CreatedAt = today.AddDays(-2)
        };
        db.RentalOrders.Add(order2);
        await db.SaveChangesAsync();

        var pickup2Res = await booking.RecordPickupAsync(order2.Id, admin.Id, new HandoverPickupVm
        {
            HandoverAt = order2.PickupExpectedAt,
            OdometerKm = 5_120,
            FuelLevel = "Đầy bình (100%)",
            VehicleCondition = "Xe nguyên vẹn, đủ phụ kiện.",
            DepositCollected = 2_000_000m,
            PrepaidRentalAmount = 0m,
            PaymentMethod = PaymentMethod.Cash
        });
        Assert.True(pickup2Res.Success);

        var actualReturn2 = order2.ReturnExpectedAt.AddHours(4); // Trễ 4 giờ -> phí gợi ý 150.000đ
        var preview2 = await payment.PreviewSettlementAsync(order2.Id, actualReturn2, damageOrOtherFee: 100_000m, useDepositOffset: true);
        Assert.Equal(150_000m, preview2.SuggestedLateFee);
        Assert.Equal(550_000m, preview2.DepositOffsetAmount);
        Assert.Equal(1_450_000m, preview2.CashRefundToCustomer);

        var return2Res = await booking.RecordReturnAndSettleAsync(order2.Id, admin.Id, new HandoverReturnVm
        {
            ReturnActualAt = actualReturn2,
            OdometerKm = 5_260,
            FuelLevel = "Đầy bình (100%)",
            VehicleCondition = "Vỡ gương chiếu hậu trái.",
            FinalLateFee = 150_000m,
            DamageOrOtherFee = 100_000m,
            DamageNote = "Vỡ gương chiếu hậu trái",
            UseDepositOffset = true,
            CashPaymentMethod = PaymentMethod.Cash,
            ConfirmIrreversible = true
        });
        Assert.True(return2Res.Success);

        var summaryAfter2 = await payment.GetOrderFinancialSummaryAsync(order2.Id);
        Assert.Equal(2_000_000m, summaryAfter2.DepositCollected);
        Assert.Equal(550_000m, summaryAfter2.DepositOffsetAmount);
        Assert.Equal(1_450_000m, summaryAfter2.DepositRefunded);
        Assert.Equal(0m, summaryAfter2.DepositHeld);
        Assert.Equal(550_000m, summaryAfter2.NetRevenue);

        // --- TC-24: Đối soát ReportService.GetRevenueReportAsync khớp từng đồng ---
        var revenueReport = await report.GetRevenueReportAsync(new RevenueReportFilterVm
        {
            FromDate = today.AddDays(-5),
            ToDate = today.AddDays(1),
            GroupBy = "day"
        });

        Assert.Equal(600_000m, revenueReport.TotalRentalFee);
        Assert.Equal(250_000m, revenueReport.TotalSurcharge);
        Assert.Equal(850_000m, revenueReport.TotalNetRevenue);
        Assert.Equal(4_000_000m, revenueReport.TotalDepositCollected);
        Assert.Equal(550_000m, revenueReport.TotalDepositOffset);
        Assert.Equal(3_450_000m, revenueReport.TotalDepositRefunded);
        Assert.Equal(0m, revenueReport.CurrentTotalDepositHeld);
    }

    [Fact]
    public async Task TC26_TC27_TC28_TC29_Authorization_Csrf_ChatbotPlainText_Fallback_AndRateLimit()
    {
        await using var db = CreateInMemoryDb();
        var (booking, _, _) = CreateCoreServices(db);
        var (_, custA, custB, _, v1, _, _, _) = await SeedBaselineAsync(db);
        var today = VietnamTime.Today;

        // TC-26 (1) - BR-16: Khách B không được hủy hoặc xem đơn của Khách A -> FORBIDDEN
        var orderA = await booking.CreateOrderAsync(custA.Id, new CreateBookingVm
        {
            VehicleId = v1.Id,
            PickupAt = today.AddDays(2).AddHours(9),
            ReturnAt = today.AddDays(3).AddHours(9)
        });
        Assert.True(orderA.Success);

        var forbiddenCancel = await booking.SelfCancelPendingAsync(orderA.Data!.Id, custB.Id);
        Assert.False(forbiddenCancel.Success);
        Assert.Equal("FORBIDDEN", forbiddenCancel.ErrorCode);

        var forbiddenDetail = await booking.GetCustomerOrderDetailAsync(orderA.Data.Id, custB.Id);
        Assert.False(forbiddenDetail.Success);
        Assert.Equal("FORBIDDEN", forbiddenDetail.ErrorCode);

        // TC-26 (2) - NFR-03: HTTP Integration Test POST /Chat/Ask thiếu CSRF token trả 400 BadRequest
        var webDbName = Guid.NewGuid().ToString();
        await using (var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("environment", "Testing");
                builder.ConfigureServices(services =>
                {
                    var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<MotoRentDbContext>));
                    if (descriptor != null) services.Remove(descriptor);
                    services.AddDbContext<MotoRentDbContext>(o => o.UseInMemoryDatabase(webDbName));
                });
            }))
        {
            using var client = factory.CreateClient();
            var csrfMissingResp = await client.PostAsJsonAsync("/Chat/Ask", new ChatAskRequestVm
            {
                Question = "Thuê xe cần giấy tờ gì?"
            });
            Assert.Equal(HttpStatusCode.BadRequest, csrfMissingResp.StatusCode);
        }

        // Seed FAQ cho ChatbotService tests
        db.PolicyFaqs.Add(new PolicyFaq
        {
            Category = PolicyFaqCategories.TienCoc,
            Question = "Mức tiền đặt cọc thuê xe là bao nhiêu?",
            Answer = "Mức cọc từ 1.000.000đ đến 3.000.000đ nộp trực tiếp tại quầy và hoàn trả ngay khi trả xe.",
            Keywords = "tiền cọc, đặt cọc, hoàn cọc",
            DisplayOrder = 1,
            IsActive = true
        });
        await db.SaveChangesAsync();

        var policyOpts = Options.Create(new RentalPolicyOptions());

        // TC-29: ChatbotService lọc sạch ký tự ** Markdown khi FakeLlmClient trả về **Wave Alpha**
        using var cache1 = new MemoryCache(new MemoryCacheOptions());
        var markdownBot = new ChatbotService(
            db,
            new FakeLlmClient((_, _, _) => Task.FromResult("Gợi ý mẫu **Wave Alpha** giá **100.000 đ/ngày**.\n### Thủ tục\n* Mang `CCCD gắn chip` bản gốc.")),
            cache1,
            Options.Create(new GeminiOptions { MaxRequestsPerMinute = 2 }),
            policyOpts,
            NullLogger<ChatbotService>.Instance);

        var cleanRes = await markdownBot.AskAsync("Tư vấn xe tiết kiệm xăng", custA.Id, "session-markdown");
        Assert.True(cleanRes.Success);
        Assert.False(cleanRes.IsFallback);
        Assert.Contains("Wave Alpha", cleanRes.Reply);
        Assert.DoesNotContain("**", cleanRes.Reply);
        Assert.DoesNotContain("###", cleanRes.Reply);
        Assert.DoesNotContain("`", cleanRes.Reply);

        // TC-27: Vượt MaxRequestsPerMinute (2 câu/phút) -> câu thứ 3 bị chặn RATE_LIMITED
        var secondOk = await markdownBot.AskAsync("Giờ mở cửa?", custA.Id, "session-markdown");
        Assert.True(secondOk.Success);

        var thirdRateLimited = await markdownBot.AskAsync("Câu hỏi thứ 3 liên tiếp", custA.Id, "session-markdown");
        Assert.False(thirdRateLimited.Success);
        Assert.Equal("RATE_LIMITED", thirdRateLimited.ErrorCode);

        // TC-28: FakeLlmClient ném lỗi mạng -> kích hoạt IsFallback = true kèm MatchedFaqs
        using var cache2 = new MemoryCache(new MemoryCacheOptions());
        var fallbackBot = new ChatbotService(
            db,
            new FakeLlmClient((_, _, _) => throw new HttpRequestException("Simulated Gemini network timeout")),
            cache2,
            Options.Create(new GeminiOptions { MaxRequestsPerMinute = 10 }),
            policyOpts,
            NullLogger<ChatbotService>.Instance);

        var fallbackRes = await fallbackBot.AskAsync("Thuê xe cần đặt cọc bao nhiêu tiền?", null, "session-fallback");
        Assert.True(fallbackRes.Success);
        Assert.True(fallbackRes.IsFallback);
        Assert.Equal("AI_TEMPORARILY_UNAVAILABLE", fallbackRes.ErrorCode);
        Assert.NotNull(fallbackRes.MatchedFaqs);
        Assert.NotEmpty(fallbackRes.MatchedFaqs!);
    }

    [Fact]
    public async Task DbInitializer_SeedsExactCounts_ZeroCompletedDepositHeld_AndIsIdempotent()
    {
        var dbName = Guid.NewGuid().ToString();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<MotoRentDbContext>(o => o.UseInMemoryDatabase(dbName));

        await using var provider = services.BuildServiceProvider();

        // Chạy lần 1 và lần 2 liên tiếp để kiểm chứng tính Idempotent
        await DbInitializer.InitializeAsync(provider);
        await DbInitializer.InitializeAsync(provider);

        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MotoRentDbContext>();
        var (_, payment, _) = CreateCoreServices(db);

        Assert.Equal(31, await db.Users.CountAsync());
        Assert.Equal(1, await db.Users.CountAsync(u => u.Role == UserRole.Admin));
        Assert.Equal(30, await db.Users.CountAsync(u => u.Role == UserRole.Customer));
        Assert.Equal(4, await db.VehicleTypes.CountAsync());
        Assert.Equal(20, await db.Vehicles.CountAsync());
        Assert.Equal(20, await db.PolicyFaqs.CountAsync());
        Assert.Equal(60, await db.RentalOrders.CountAsync());

        // Kiểm tra phân bổ trạng thái chuẩn: 28 Completed + 5 InProgress + 8 Confirmed + 10 Pending + 9 Cancelled/Rejected
        Assert.Equal(28, await db.RentalOrders.CountAsync(o => o.Status == RentalOrderStatus.Completed));
        Assert.Equal(5, await db.RentalOrders.CountAsync(o => o.Status == RentalOrderStatus.InProgress));
        Assert.Equal(8, await db.RentalOrders.CountAsync(o => o.Status == RentalOrderStatus.Confirmed));
        Assert.Equal(10, await db.RentalOrders.CountAsync(o => o.Status == RentalOrderStatus.Pending));
        Assert.Equal(9, await db.RentalOrders.CountAsync(o => o.Status == RentalOrderStatus.Cancelled || o.Status == RentalOrderStatus.Rejected));

        // Mọi dòng Payment đều thỏa mãn Amount > 0 và cả 28 đơn Completed đều có DepositHeld == 0
        Assert.False(await db.Payments.AnyAsync(p => p.Amount <= 0));

        var completedOrderIds = await db.RentalOrders
            .Where(o => o.Status == RentalOrderStatus.Completed)
            .Select(o => o.Id)
            .ToListAsync();

        foreach (int orderId in completedOrderIds)
        {
            var fin = await payment.GetOrderFinancialSummaryAsync(orderId);
            Assert.Equal(0m, fin.DepositHeld);
        }

        // Không có bất kỳ 2 đơn Confirmed/InProgress nào giao cắt lịch trên cùng một chiếc xe
        var lockedOrders = await db.RentalOrders
            .AsNoTracking()
            .Where(o => o.Status == RentalOrderStatus.Confirmed || o.Status == RentalOrderStatus.InProgress)
            .ToListAsync();

        foreach (var grp in lockedOrders.GroupBy(o => o.VehicleId))
        {
            var list = grp.OrderBy(o => o.PickupExpectedAt).ToList();
            for (int i = 0; i < list.Count; i++)
            {
                for (int j = i + 1; j < list.Count; j++)
                {
                    Assert.False(RentalPriceCalculator.IsOverlapping(
                        list[i].PickupExpectedAt, list[i].ReturnExpectedAt,
                        list[j].PickupExpectedAt, list[j].ReturnExpectedAt));
                }
            }
        }
    }
}
