using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Implementations;

namespace MotoRent.Tests;

/// <summary>
/// Kiểm thử tương tranh thực tế trên SQL Server .\SQLEXPRESS01 (TC-14, BR-09):
/// Xác minh Giao dịch Serializable + khóa dòng xe RowVersion + Trigger TRG_RentalOrders_PreventOverlap
/// chặn tuyệt đối tình trạng xác nhận trùng lịch khi nhiều tác vụ bắn đồng thời.
/// </summary>
public class ConcurrencyConfirmTests
{
    private static MotoRentDbContext CreateSqlServerDb(string connectionString)
    {
        var options = new DbContextOptionsBuilder<MotoRentDbContext>()
            .UseSqlServer(connectionString)
            .Options;
        return new MotoRentDbContext(options);
    }

    [Fact]
    public async Task TC14_BR09_ConcurrentConfirmOrdersOnSameVehicle_AllowsExactlyOneConfirmed_OnRealSqlServer()
    {
        var dbName = $"MotoRent_Concurrency_{Guid.NewGuid():N}"[..30];
        var connectionString = $"Server=.\\SQLEXPRESS01;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True";

        try
        {
            int adminId;
            int vehicleId;
            var pendingOrderIds = new List<int>(5);

            // 1. Khởi tạo CSDL tạm thời đầy đủ 10 bảng, Indexes, RowVersion và Trigger TRG_RentalOrders_PreventOverlap
            await using (var setupDb = CreateSqlServerDb(connectionString))
            {
                await setupDb.Database.MigrateAsync();

                var today = VietnamTime.Today;
                var now = VietnamTime.Now;

                var admin = new User
                {
                    FullName = "Admin Concurrency",
                    Email = "admin@concurrency.local",
                    PhoneNumber = "0988999000",
                    PasswordHash = "hashed_pwd",
                    Role = UserRole.Admin,
                    IsActive = true,
                    CreatedAt = now
                };
                setupDb.Users.Add(admin);

                var customers = new List<User>(5);
                for (int i = 1; i <= 5; i++)
                {
                    var cust = new User
                    {
                        FullName = $"Khách Tương Tranh {i}",
                        Email = $"khach{i}@concurrency.local",
                        PhoneNumber = $"091500000{i}",
                        PasswordHash = "hashed_pwd",
                        Role = UserRole.Customer,
                        IsActive = true,
                        CreatedAt = now
                    };
                    customers.Add(cust);
                    setupDb.Users.Add(cust);
                }

                var vehicleType = new VehicleType
                {
                    Name = "Xe tay ga đô thị",
                    DefaultDeposit = 2_000_000m,
                    IsActive = true
                };
                setupDb.VehicleTypes.Add(vehicleType);
                await setupDb.SaveChangesAsync();

                var vehicle = new Vehicle
                {
                    VehicleTypeId = vehicleType.Id,
                    LicensePlate = "20B1-777.88",
                    Brand = "Honda",
                    ModelName = "Vision 110 Smartkey",
                    ManufactureYear = 2024,
                    Color = "Trắng",
                    DailyPrice = 150_000m,
                    DepositAmount = 2_000_000m,
                    Status = VehicleStatus.Available,
                    CreatedAt = now
                };
                setupDb.Vehicles.Add(vehicle);
                await setupDb.SaveChangesAsync();

                adminId = admin.Id;
                vehicleId = vehicle.Id;

                var pickupAt = today.AddDays(2).AddHours(9);
                var returnAt = today.AddDays(4).AddHours(9);

                for (int i = 0; i < 5; i++)
                {
                    var order = new RentalOrder
                    {
                        OrderCode = $"MR-CONC-000{i + 1}",
                        UserId = customers[i].Id,
                        VehicleId = vehicleId,
                        PickupExpectedAt = pickupAt,
                        ReturnExpectedAt = returnAt,
                        RentalDays = 2,
                        UnitPriceSnapshot = 150_000m,
                        ExpectedRentalAmount = 300_000m,
                        RequiredDeposit = 2_000_000m,
                        Status = RentalOrderStatus.Pending,
                        CancelSubType = CancelSubType.None,
                        CreatedAt = now
                    };
                    setupDb.RentalOrders.Add(order);
                }

                await setupDb.SaveChangesAsync();
                pendingOrderIds.AddRange(await setupDb.RentalOrders
                    .OrderBy(o => o.Id)
                    .Select(o => o.Id)
                    .ToListAsync());
            }

            // 2. Bắn đồng thời 5 tác vụ xác nhận song song trên 5 MotoRentDbContext độc lập
            var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var tasks = pendingOrderIds.Select(orderId => Task.Run(async () =>
            {
                await using var taskDb = CreateSqlServerDb(connectionString);
                var policy = Options.Create(new RentalPolicyOptions());
                var paymentService = new PaymentService(taskDb, policy);
                var bookingService = new BookingService(taskDb, paymentService, policy);

                await startGate.Task;
                return await bookingService.ConfirmOrderAsync(orderId, adminId);
            })).ToArray();

            startGate.SetResult();
            var results = await Task.WhenAll(tasks);

            // 3. Khẳng định: Đúng 1 tác vụ thành công, 4 tác vụ bị từ chối an toàn (không bắn ngoại lệ chưa bắt)
            Assert.Equal(1, results.Count(r => r.Success));
            Assert.Equal(4, results.Count(r => !r.Success));
            Assert.All(results.Where(r => !r.Success), r =>
                Assert.True(
                    r.ErrorCode is "SCHEDULE_CONFLICT" or "CONCURRENCY_CONFLICT",
                    $"Mã lỗi trả về không khớp kỳ vọng: {r.ErrorCode} ({r.Message})"));

            // 4. Truy vấn lại trực tiếp SQL Server đối chứng trạng thái lưu trữ thực tế
            await using (var verifyDb = CreateSqlServerDb(connectionString))
            {
                var ordersInDb = await verifyDb.RentalOrders
                    .AsNoTracking()
                    .Where(o => o.VehicleId == vehicleId)
                    .ToListAsync();

                Assert.Equal(5, ordersInDb.Count);
                Assert.Equal(1, ordersInDb.Count(o => o.Status == RentalOrderStatus.Confirmed));
                Assert.Equal(4, ordersInDb.Count(o => o.Status == RentalOrderStatus.Pending));
            }
        }
        finally
        {
            await using var cleanupDb = CreateSqlServerDb(connectionString);
            await cleanupDb.Database.EnsureDeletedAsync();
        }
    }
}
