using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MotoRent.Web.Data;
using MotoRent.Web.Data.Seed;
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
