using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MotoRent.Web.Data;
using MotoRent.Web.Data.Seed;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;

namespace MotoRent.Tests;

[Trait("Category", "SqlServer")]
public class SqlScriptTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IdempotentScript_InstallsTwice_SeedsOnce_AndRejectsOverlaps(bool useDeliveredScript)
    {
        var databaseName = $"MotoRent_Script_{Guid.NewGuid():N}";
        var connectionString = $"Server=.\\SQLEXPRESS01;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<MotoRentDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        try
        {
            await using (var master = new SqlConnection(
                "Server=.\\SQLEXPRESS01;Database=master;Trusted_Connection=True;TrustServerCertificate=True"))
            {
                await master.OpenAsync();
                await using var create = master.CreateCommand();
                // The identifier is generated here, never supplied by a caller.
                create.CommandText = $"CREATE DATABASE [{databaseName}]";
                await create.ExecuteNonQueryAsync();
            }

            await using var db = new MotoRentDbContext(options);
            var sql = useDeliveredScript
                ? await File.ReadAllTextAsync(FindDeliveredScript())
                : db.GetService<IMigrator>().GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent);

            await using (var connection = new SqlConnection(connectionString))
            {
                await connection.OpenAsync();
                for (var run = 0; run < 2; run++)
                {
                    foreach (var batch in Regex.Split(sql, @"^\s*GO\s*(?:--.*)?$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
                    {
                        if (string.IsNullOrWhiteSpace(batch)) continue;
                        await using var command = connection.CreateCommand();
                        command.CommandText = batch;
                        await command.ExecuteNonQueryAsync();
                    }
                }
            }

            Assert.Single(await db.Database.GetAppliedMigrationsAsync());

            if (useDeliveredScript)
            {
                // The standalone delivery must work before any application startup/DbInitializer call.
                Assert.Equal(31, await db.Users.CountAsync());
                Assert.Equal(20, await db.Vehicles.CountAsync());
                Assert.Equal(60, await db.RentalOrders.CountAsync());
                Assert.Equal(20, await db.PolicyFaqs.CountAsync());
                var admin = await db.Users.AsNoTracking().SingleAsync(user => user.Email == "admin@motorent.vn");
                Assert.NotEqual(PasswordVerificationResult.Failed,
                    new PasswordHasher<User>().VerifyHashedPassword(admin, admin.PasswordHash, "Admin@123"));
                var overlapDemo = await db.RentalOrders.AsNoTracking()
                    .Where(order => order.Status == RentalOrderStatus.Pending)
                    .OrderBy(order => order.PickupExpectedAt).FirstAsync();
                Assert.Equal(VietnamTime.Today.AddDays(2), overlapDemo.PickupExpectedAt.Date);
                var allOrders = await db.RentalOrders.AsNoTracking().ToListAsync();
                Assert.All(allOrders, order => Assert.StartsWith($"MR-{order.CreatedAt:yyyyMMdd}-", order.OrderCode));
                await AssertCancellationTimingAsync(db, VietnamTime.Now);
            }

            await using (var services = new ServiceCollection()
                .AddLogging()
                .AddDbContext<MotoRentDbContext>(builder => builder.UseSqlServer(connectionString))
                .BuildServiceProvider())
            {
                // Same supported installation path as starting the web app after SSMS.
                await DbInitializer.InitializeAsync(services);
                await DbInitializer.InitializeAsync(services);
            }

            Assert.Equal(31, await db.Users.CountAsync());
            Assert.Equal(4, await db.VehicleTypes.CountAsync());
            Assert.Equal(20, await db.Vehicles.CountAsync());
            Assert.Equal(60, await db.RentalOrders.CountAsync());
            Assert.Equal(20, await db.PolicyFaqs.CountAsync());

            var existing = await db.RentalOrders.AsNoTracking()
                .FirstAsync(order => order.Status == RentalOrderStatus.Confirmed);
            db.RentalOrders.Add(new RentalOrder
            {
                OrderCode = "MR-SCRIPT-OVERLAP",
                UserId = existing.UserId,
                VehicleId = existing.VehicleId,
                PickupExpectedAt = existing.PickupExpectedAt,
                ReturnExpectedAt = existing.ReturnExpectedAt,
                RentalDays = existing.RentalDays,
                UnitPriceSnapshot = existing.UnitPriceSnapshot,
                ExpectedRentalAmount = existing.ExpectedRentalAmount,
                RequiredDeposit = existing.RequiredDeposit,
                Status = RentalOrderStatus.Confirmed
            });

            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            var sqlError = Assert.IsType<SqlException>(error.GetBaseException());
            Assert.Contains(sqlError.Errors.Cast<SqlError>(), item => item.Number == 50001);
            db.ChangeTracker.Clear();
            Assert.Equal(60, await db.RentalOrders.CountAsync());
        }
        finally
        {
            await using var cleanup = new MotoRentDbContext(options);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Theory]
    [InlineData(0, 0, 7)]
    [InlineData(18, 0, 20)]
    [InlineData(20, 1, 7)]
    [InlineData(23, 1, 7)]
    public async Task DeliveredScript_RecomputesNearCancellationAtInstallTime(int installHour, int pickupDayOffset, int pickupHour)
    {
        var databaseName = $"MotoRent_Script_{Guid.NewGuid():N}";
        var connectionString = $"Server=.\\SQLEXPRESS01;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<MotoRentDbContext>().UseSqlServer(connectionString).Options;
        // Exercise the delivered script at a different time/day from export, including closing hours.
        var seedNow = new DateTime(2026, 1, 12, installHour, 0, 0);
        const string clockDeclaration = "DECLARE @SeedNow datetime2(7) = CONVERT(datetime2(7), SWITCHOFFSET(SYSDATETIMEOFFSET(), '+07:00'));";
        var sql = await File.ReadAllTextAsync(FindDeliveredScript());
        Assert.Contains(clockDeclaration, sql);
        sql = sql.Replace(clockDeclaration, $"DECLARE @SeedNow datetime2(7) = '{seedNow:O}';", StringComparison.Ordinal);
        try
        {
            await using (var master = new SqlConnection("Server=.\\SQLEXPRESS01;Database=master;Trusted_Connection=True;TrustServerCertificate=True"))
            {
                await master.OpenAsync();
                await using var create = master.CreateCommand();
                create.CommandText = $"CREATE DATABASE [{databaseName}]";
                await create.ExecuteNonQueryAsync();
            }
            await using (var connection = new SqlConnection(connectionString))
            {
                await connection.OpenAsync();
                foreach (var batch in Regex.Split(sql, @"^\s*GO\s*(?:--.*)?$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
                {
                    if (string.IsNullOrWhiteSpace(batch)) continue;
                    await using var command = connection.CreateCommand();
                    command.CommandText = batch;
                    await command.ExecuteNonQueryAsync();
                }
            }
            await using var db = new MotoRentDbContext(options);
            await AssertCancellationTimingAsync(db, seedNow);
            var near = await db.CancelRequests.Include(request => request.RentalOrder)
                .SingleAsync(request => request.Status == CancelRequestStatus.Pending && request.IsWithin24Hours);
            Assert.Equal(seedNow.Date.AddDays(pickupDayOffset).AddHours(pickupHour), near.RentalOrder!.PickupExpectedAt);
            Assert.Equal(near.RentalOrder.PickupExpectedAt.AddDays(1), near.RentalOrder.ReturnExpectedAt);
            Assert.Equal(seedNow.AddMinutes(-40), near.RequestedAt);
        }
        finally
        {
            await using var cleanup = new MotoRentDbContext(options);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    private static async Task AssertCancellationTimingAsync(MotoRentDbContext db, DateTime now)
    {
        var requests = await db.CancelRequests.AsNoTracking().Include(request => request.RentalOrder)
            .ThenInclude(order => order!.StatusHistories).ToListAsync();
        Assert.Equal(4, requests.Count);
        foreach (var request in requests)
        {
            var order = request.RentalOrder!;
            var notice = order.PickupExpectedAt - request.RequestedAt;
            Assert.True(notice > TimeSpan.Zero);
            Assert.Equal(notice < TimeSpan.FromHours(24), request.IsWithin24Hours);
            Assert.True(request.RequestedAt <= now);
            Assert.True(VietnamTime.IsWithinStoreHours(order.PickupExpectedAt));
            Assert.True(VietnamTime.IsWithinStoreHours(order.ReturnExpectedAt));
            var confirmed = Assert.Single(order.StatusHistories, history => history.NewStatus == RentalOrderStatus.Confirmed);
            Assert.True(request.RequestedAt >= confirmed.ChangedAt);
        }
        foreach (var status in new[] { CancelRequestStatus.Pending, CancelRequestStatus.Approved })
        {
            Assert.Single(requests, request => request.Status == status && request.IsWithin24Hours);
            Assert.Single(requests, request => request.Status == status && !request.IsWithin24Hours);
        }
        var upcoming = Assert.Single(requests, request => request.Status == CancelRequestStatus.Pending && request.IsWithin24Hours);
        Assert.InRange(upcoming.RentalOrder!.PickupExpectedAt - now, TimeSpan.FromTicks(1), TimeSpan.FromHours(24));
    }

    [Fact]
    public async Task DeliveredScript_LeavesExistingApplicationDataUnchanged()
    {
        var databaseName = $"MotoRent_Script_{Guid.NewGuid():N}";
        var connectionString = $"Server=.\\SQLEXPRESS01;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<MotoRentDbContext>().UseSqlServer(connectionString).Options;
        try
        {
            await using var db = new MotoRentDbContext(options);
            await db.Database.MigrateAsync();
            db.Users.Add(new User
            {
                FullName = "Existing customer", Email = "existing@script.test", PhoneNumber = "0900123456",
                PasswordHash = "unchanged-hash", Role = UserRole.Customer, IsActive = true,
                CreatedAt = new DateTime(2026, 1, 1, 9, 0, 0)
            });
            await db.SaveChangesAsync();
            var sql = await File.ReadAllTextAsync(FindDeliveredScript());
            await using (var connection = new SqlConnection(connectionString))
            {
                await connection.OpenAsync();
                foreach (var batch in Regex.Split(sql, @"^\s*GO\s*(?:--.*)?$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
                {
                    if (string.IsNullOrWhiteSpace(batch)) continue;
                    await using var command = connection.CreateCommand();
                    command.CommandText = batch;
                    await command.ExecuteNonQueryAsync();
                }
            }
            db.ChangeTracker.Clear();
            var customer = Assert.Single(await db.Users.ToListAsync());
            Assert.Equal("unchanged-hash", customer.PasswordHash);
            Assert.Equal(new DateTime(2026, 1, 1, 9, 0, 0), customer.CreatedAt);
            Assert.Equal(0, await db.RentalOrders.CountAsync());
            Assert.Equal(0, await db.Vehicles.CountAsync());
            Assert.Equal(0, await db.PolicyFaqs.CountAsync());
        }
        finally
        {
            await using var cleanup = new MotoRentDbContext(options);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    private static string FindDeliveredScript()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MotoRent.sln")))
                return Path.Combine(directory.FullName, "scripts", "schema-and-seed.sql");
            directory = directory.Parent;
        }

        throw new FileNotFoundException("Không tìm thấy scripts/schema-and-seed.sql trong checkout đang kiểm thử.");
    }
}
