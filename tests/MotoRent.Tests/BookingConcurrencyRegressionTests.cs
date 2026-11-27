using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Implementations;
using MotoRent.Web.ViewModels.Booking;

namespace MotoRent.Tests;

[Trait("Category", "SqlServer")]
public class BookingConcurrencyRegressionTests
{
    [Fact]
    public async Task ConcurrentDuplicatePendingRequests_CreateExactlyOneOrder()
    {
        await using var fixture = await BookingGuardSqlDatabase.CreateAsync();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pickup = VietnamTime.Today.AddDays(3).AddHours(9);
        var tasks = Enumerable.Range(0, 5).Select(async _ =>
        {
            await using var db = fixture.Open(new SlowSaveInterceptor());
            await gate.Task;
            return await BookingGuardSqlDatabase.Booking(db).CreateOrderAsync(fixture.CustomerId,
                new CreateBookingVm { VehicleId = fixture.VehicleIds[0], PickupAt = pickup, ReturnAt = pickup.AddDays(2) });
        }).ToArray();
        gate.SetResult();
        var results = await Task.WhenAll(tasks);

        Assert.Single(results, result => result.Success);
        Assert.All(results.Where(result => !result.Success), result => Assert.Equal("DUPLICATE_PENDING_ORDER", result.ErrorCode));
        await using var verify = fixture.Open();
        var order = Assert.Single(await verify.RentalOrders.AsNoTracking().ToListAsync());
        Assert.Equal(RentalOrderStatus.Pending, order.Status);
        Assert.Equal(order.RentalDays * order.UnitPriceSnapshot, order.ExpectedRentalAmount);
        Assert.Single(await verify.OrderStatusHistories.ToListAsync());
    }

    [Fact]
    public async Task ConcurrentDifferentVehicles_CannotExceedThreePendingOrders()
    {
        await using var fixture = await BookingGuardSqlDatabase.CreateAsync();
        await fixture.AddOrderAsync(RentalOrderStatus.Pending, VietnamTime.Today.AddDays(10).AddHours(9));
        await fixture.AddOrderAsync(RentalOrderStatus.Pending, VietnamTime.Today.AddDays(14).AddHours(9));
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pickup = VietnamTime.Today.AddDays(3).AddHours(9);
        var tasks = fixture.VehicleIds.Select(async vehicleId =>
        {
            await using var db = fixture.Open(new SlowSaveInterceptor());
            await gate.Task;
            return await BookingGuardSqlDatabase.Booking(db).CreateOrderAsync(fixture.CustomerId,
                new CreateBookingVm { VehicleId = vehicleId, PickupAt = pickup, ReturnAt = pickup.AddDays(2) });
        }).ToArray();
        gate.SetResult();
        var results = await Task.WhenAll(tasks);

        Assert.Single(results, result => result.Success);
        Assert.All(results.Where(result => !result.Success), result => Assert.Equal("MAX_PENDING_EXCEEDED", result.ErrorCode));
        await using var verify = fixture.Open();
        Assert.Equal(3, await verify.RentalOrders.CountAsync(o => o.Status == RentalOrderStatus.Pending));
    }

    // A slow write widens the real request overlap without placing a barrier inside a lock.
    private sealed class SlowSaveInterceptor : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await Task.Delay(150, cancellationToken);
            return result;
        }
    }
}

internal sealed class BookingGuardSqlDatabase : IAsyncDisposable
{
    private readonly string _connectionString = $"Server=.\\SQLEXPRESS01;Database=MotoRent_BookingGuard_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
    public int AdminId { get; private set; }
    public int CustomerId { get; private set; }
    public List<int> VehicleIds { get; private set; } = [];

    public MotoRentDbContext Open(IInterceptor? interceptor = null)
    {
        var options = new DbContextOptionsBuilder<MotoRentDbContext>().UseSqlServer(_connectionString);
        if (interceptor is not null) options.AddInterceptors(interceptor);
        return new MotoRentDbContext(options.Options);
    }

    public static BookingService Booking(MotoRentDbContext db)
    {
        var policy = Options.Create(new RentalPolicyOptions());
        return new BookingService(db, new PaymentService(db, policy), policy);
    }

    public static async Task<BookingGuardSqlDatabase> CreateAsync()
    {
        var fixture = new BookingGuardSqlDatabase();
        try
        {
            await using var db = fixture.Open();
            await db.Database.MigrateAsync();
            var admin = new User { FullName = "Guard Admin", Email = "admin@guard.test", PhoneNumber = "0900000001", PasswordHash = "test", Role = UserRole.Admin };
            var customer = new User { FullName = "Guard Customer", Email = "customer@guard.test", PhoneNumber = "0900000002", PasswordHash = "test" };
            var type = new VehicleType { Name = "Guard scooters" };
            db.AddRange(admin, customer, type);
            await db.SaveChangesAsync();
            var vehicles = Enumerable.Range(0, 5).Select(index => new Vehicle
            {
                VehicleTypeId = type.Id, LicensePlate = $"20B1-990.0{index}", Brand = "Honda", ModelName = "Guard",
                ManufactureYear = 2024, Color = "Black", DailyPrice = 150_000m, DepositAmount = 2_000_000m
            }).ToList();
            db.Vehicles.AddRange(vehicles);
            await db.SaveChangesAsync();
            fixture.AdminId = admin.Id;
            fixture.CustomerId = customer.Id;
            fixture.VehicleIds = vehicles.Select(vehicle => vehicle.Id).ToList();
            return fixture;
        }
        catch
        {
            await fixture.DisposeAsync();
            throw;
        }
    }

    public async Task<int> AddOrderAsync(RentalOrderStatus status, DateTime pickup, int vehicleIndex = 0, bool deposit = false)
    {
        await using var db = Open();
        var order = new RentalOrder
        {
            OrderCode = "GUARD-" + Guid.NewGuid().ToString("N")[..20], UserId = CustomerId, VehicleId = VehicleIds[vehicleIndex],
            PickupExpectedAt = pickup, ReturnExpectedAt = pickup.AddDays(2), RentalDays = 2,
            UnitPriceSnapshot = 150_000m, ExpectedRentalAmount = 300_000m, RequiredDeposit = 2_000_000m,
            Status = status, CreatedAt = pickup.AddDays(-1), PickupActualAt = status == RentalOrderStatus.InProgress ? pickup : null
        };
        db.RentalOrders.Add(order);
        await db.SaveChangesAsync();
        if (deposit)
        {
            db.Payments.Add(new Payment { RentalOrderId = order.Id, PaymentType = PaymentType.Deposit, Amount = 2_000_000m, RecordedByAdminId = AdminId });
            await db.SaveChangesAsync();
        }
        return order.Id;
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = Open();
        await db.Database.EnsureDeletedAsync();
        Assert.False(await db.Database.CanConnectAsync(), "Temporary regression database was not removed.");
    }
}
