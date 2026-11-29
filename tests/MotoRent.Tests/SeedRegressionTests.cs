using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotoRent.Web.Data;
using MotoRent.Web.Data.Seed;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;

namespace MotoRent.Tests;

public class SeedRegressionTests
{
    [Fact]
    public async Task ExistingFaqs_UpdateDemoHotlineWithoutReplacingCustomContent()
    {
        await using var provider = CreateProvider();
        using (var setup = provider.CreateScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<MotoRentDbContext>();
            db.PolicyFaqs.Add(new PolicyFaq
            {
                Category = "SuCoVaPhuKien", Question = "Contact",
                Answer = "Call 0988.123.456 for assistance.", Keywords = null
            });
            await db.SaveChangesAsync();
        }

        await DbInitializer.InitializeAsync(provider);
        await DbInitializer.InitializeAsync(provider);

        using var scope = provider.CreateScope();
        var faq = await scope.ServiceProvider.GetRequiredService<MotoRentDbContext>().PolicyFaqs.SingleAsync();
        Assert.Equal("Call 0325463641 for assistance.", faq.Answer);
        Assert.Null(faq.Keywords);
    }

    private static ServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();
        var databaseName = Guid.NewGuid().ToString();
        services.AddLogging();
        services.AddDbContext<MotoRentDbContext>(options =>
            options.UseInMemoryDatabase(databaseName));
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task CancellationSamples_HaveConsistentTimingAndBothNoticePeriods()
    {
        await using var provider = CreateProvider();
        await DbInitializer.InitializeAsync(provider);

        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MotoRentDbContext>();
        var requests = await db.CancelRequests
            .Include(request => request.RentalOrder)
            .ThenInclude(order => order!.StatusHistories)
            .ToListAsync();

        Assert.Equal(4, requests.Count);
        foreach (var request in requests)
        {
            var order = request.RentalOrder!;
            var notice = order.PickupExpectedAt - request.RequestedAt;
            Assert.True(notice > TimeSpan.Zero);
            Assert.Equal(notice < TimeSpan.FromHours(24), request.IsWithin24Hours);
            Assert.True(request.RequestedAt <= VietnamTime.Now);
            Assert.True(VietnamTime.IsWithinStoreHours(order.PickupExpectedAt));
            Assert.True(VietnamTime.IsWithinStoreHours(order.ReturnExpectedAt));

            var confirmation = Assert.Single(order.StatusHistories,
                history => history.NewStatus == RentalOrderStatus.Confirmed);
            Assert.True(request.RequestedAt >= confirmation.ChangedAt);

            if (request.Status == CancelRequestStatus.Approved)
            {
                Assert.NotNull(request.ProcessedAt);
                Assert.True(request.ProcessedAt >= request.RequestedAt);
                Assert.True(request.ProcessedAt < order.PickupExpectedAt);
            }
        }

        foreach (var status in new[] { CancelRequestStatus.Pending, CancelRequestStatus.Approved })
        {
            var samples = requests.Where(request => request.Status == status).ToList();
            Assert.Single(samples, request => request.IsWithin24Hours);
            Assert.Single(samples, request => !request.IsWithin24Hours);
        }
    }

    [Fact]
    public async Task ExistingCustomer_DoesNotReceiveDemoOrdersOrWarnings()
    {
        await using var provider = CreateProvider();
        int existingCustomerId;
        using (var setup = provider.CreateScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<MotoRentDbContext>();
            var customer = new User
            {
                FullName = "Khách hàng thực tế",
                Email = "existing@example.test",
                PhoneNumber = "0900123456",
                PasswordHash = "existing-hash",
                Role = UserRole.Customer,
                LateCancelOrNoShowCount = 3
            };
            db.Users.Add(customer);
            await db.SaveChangesAsync();
            existingCustomerId = customer.Id;
        }

        await DbInitializer.InitializeAsync(provider);
        await DbInitializer.InitializeAsync(provider);

        using var scope = provider.CreateScope();
        var verify = scope.ServiceProvider.GetRequiredService<MotoRentDbContext>();
        Assert.Equal(60, await verify.RentalOrders.CountAsync());
        Assert.False(await verify.RentalOrders.AnyAsync(order => order.UserId == existingCustomerId));
        var unchangedCustomer = await verify.Users.SingleAsync(user => user.Id == existingCustomerId);
        Assert.Equal(3, unchangedCustomer.LateCancelOrNoShowCount);
        Assert.Equal("existing-hash", unchangedCustomer.PasswordHash);
    }

    [Theory]
    [InlineData(0, 150_000)]
    [InlineData(100_000, 150_000)]
    [InlineData(1_000_000, 2_000_000)]
    public async Task EditedSamplePrices_SkipInvalidDemoPaymentsWithoutChangingExistingData(int deposit, int dailyPrice)
    {
        await using var provider = CreateProvider();
        await DbInitializer.InitializeAsync(provider);

        using (var setup = provider.CreateScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<MotoRentDbContext>();
            // Mô phỏng CSDL giai đoạn 3: đã có đủ xe/tài khoản, chưa có giao dịch.
            db.Payments.RemoveRange(await db.Payments.ToListAsync());
            db.HandoverRecords.RemoveRange(await db.HandoverRecords.ToListAsync());
            db.CancelRequests.RemoveRange(await db.CancelRequests.ToListAsync());
            db.OrderStatusHistories.RemoveRange(await db.OrderStatusHistories.ToListAsync());
            db.RentalOrders.RemoveRange(await db.RentalOrders.ToListAsync());
            foreach (var vehicle in await db.Vehicles.ToListAsync())
            {
                vehicle.DepositAmount = deposit;
                vehicle.DailyPrice = dailyPrice;
            }
            foreach (var user in await db.Users.ToListAsync())
                user.LateCancelOrNoShowCount = 0;
            await db.SaveChangesAsync();
        }

        await DbInitializer.InitializeAsync(provider);
        await DbInitializer.InitializeAsync(provider);

        using var scope = provider.CreateScope();
        var verify = scope.ServiceProvider.GetRequiredService<MotoRentDbContext>();
        Assert.Equal(0, await verify.RentalOrders.CountAsync());
        Assert.Equal(0, await verify.Payments.CountAsync());
        Assert.All(await verify.Vehicles.ToListAsync(), vehicle =>
        {
            Assert.Equal((decimal)deposit, vehicle.DepositAmount);
            Assert.Equal((decimal)dailyPrice, vehicle.DailyPrice);
        });
        Assert.All(await verify.Users.ToListAsync(), user => Assert.Equal(0, user.LateCancelOrNoShowCount));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExistingPartialCatalog_InitializesWithoutReplacingVehicles(bool hasExistingVehicle)
    {
        await using var provider = CreateProvider();
        using (var setup = provider.CreateScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<MotoRentDbContext>();
            var type = new VehicleType
            {
                Name = "Xe số phổ thông",
                DefaultDeposit = 900_000m
            };
            db.VehicleTypes.Add(type);
            if (hasExistingVehicle)
            {
                db.Vehicles.Add(new Vehicle
                {
                    VehicleType = type,
                    LicensePlate = "29B1-999.99",
                    Brand = "Honda",
                    ModelName = "Xe cửa hàng đã nhập",
                    ManufactureYear = 2024,
                    DailyPrice = 125_000m,
                    DepositAmount = 900_000m,
                    Status = VehicleStatus.Available
                });
            }
            await db.SaveChangesAsync();
        }

        await DbInitializer.InitializeAsync(provider);
        await DbInitializer.InitializeAsync(provider);

        using var scope = provider.CreateScope();
        var verify = scope.ServiceProvider.GetRequiredService<MotoRentDbContext>();
        Assert.Equal(4, await verify.VehicleTypes.CountAsync());
        Assert.Equal(900_000m, (await verify.VehicleTypes.SingleAsync(type => type.Name == "Xe số phổ thông")).DefaultDeposit);
        Assert.Equal(hasExistingVehicle ? 1 : 20, await verify.Vehicles.CountAsync());
        Assert.Equal(hasExistingVehicle ? 0 : 60, await verify.RentalOrders.CountAsync());
        if (hasExistingVehicle)
        {
            var vehicle = await verify.Vehicles.SingleAsync();
            Assert.Equal("29B1-999.99", vehicle.LicensePlate);
            Assert.Equal(125_000m, vehicle.DailyPrice);
        }
    }
}
