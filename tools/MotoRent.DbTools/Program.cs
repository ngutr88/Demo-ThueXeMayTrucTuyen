using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MotoRent.Web.Data;
using MotoRent.Web.Data.Seed;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Enums;

namespace MotoRent.DbTools;

internal static class Program
{
    // Parent rows precede children. Values are always read from DbInitializer's database.
    private static readonly string[] Tables =
    [
        "Users", "VehicleTypes", "Vehicles", "PolicyFaqs", "RentalOrders",
        "Payments", "HandoverRecords", "CancelRequests", "OrderStatusHistories", "ChatLogs"
    ];

    private sealed record Column(string Name, bool Identity);
    private sealed record TableData(string Name, Column[] Columns, List<object?[]> Rows);

    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is not ("export" or "verify-backup"))
        {
            Console.Error.WriteLine("Usage: dotnet run --project tools/MotoRent.DbTools -- <export|verify-backup> [--server .\\SQLEXPRESS01] [--output path] [--backup-directory path]");
            return 2;
        }

        try
        {
            var server = Option(args, "--server", ".\\SQLEXPRESS01");
            var output = Path.GetFullPath(Option(args, "--output", args[0] == "export"
                ? "scripts/schema-and-seed.sql" : "TestResults/database-backup-restore.json"));
            if (args[0] == "export") await ExportAsync(server, output);
            else await VerifyBackupAsync(server, output, Path.GetFullPath(Option(args, "--backup-directory", "TestResults/database-backups")));
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"{error.GetType().Name}: {error.Message}");
            if (error is AggregateException aggregate)
                foreach (var failure in aggregate.Flatten().InnerExceptions)
                    Console.Error.WriteLine($"  {failure.GetBaseException().GetType().Name}: {failure.GetBaseException().Message}");
            return 1;
        }
    }

    private static string Option(string[] args, string name, string fallback)
    {
        var index = Array.IndexOf(args, name);
        if (index == -1) return fallback;
        if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"Missing value for {name}.");
        return args[index + 1];
    }

    private static string ConnectionString(string server, string database) => new SqlConnectionStringBuilder
    {
        DataSource = server, InitialCatalog = database, IntegratedSecurity = true,
        TrustServerCertificate = true, ConnectTimeout = 15, Pooling = false
    }.ConnectionString;

    private static DbContextOptions<MotoRentDbContext> Options(string server, string database) =>
        new DbContextOptionsBuilder<MotoRentDbContext>().UseSqlServer(ConnectionString(server, database)).Options;

    private static async Task SeedAsync(string server, string database)
    {
        RequireTemporaryDatabase(database);
        await using var services = new ServiceCollection().AddLogging()
            .AddDbContext<MotoRentDbContext>(builder => builder.UseSqlServer(ConnectionString(server, database)))
            .BuildServiceProvider();
        await DbInitializer.InitializeAsync(services);
    }

    private static async Task ExportAsync(string server, string output)
    {
        var database = $"MotoRent_Export_{Guid.NewGuid():N}";
        try
        {
            var sourceDay = VietnamTime.Today;
            await SeedAsync(server, database);
            if (VietnamTime.Today != sourceDay)
                throw new InvalidOperationException("Vietnam date changed during seeding. Run export again.");

            await using var db = new MotoRentDbContext(Options(server, database));
            var schema = db.GetService<IMigrator>().GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent);
            var tables = await SnapshotAsync(server, database);
            var clockRelativeValues = ClockRelativeValues(tables);
            var script = new StringBuilder();
            script.AppendLine("-- MotoRent standalone schema + demo data, generated from EF migrations and DbInitializer.");
            script.AppendLine("-- Select the intended database in SSMS/sqlcmd before running this file.");
            script.AppendLine("-- Schema is idempotent. Demo data is inserted only if ALL application tables are empty.");
            script.AppendLine("-- Existing application data is never replaced or merged. Re-running preserves IDs and dates.");
            script.AppendLine("-- Dates and rental order codes are shifted to the Vietnam date when this script first seeds.");
            script.AppendLine("-- The pending cancellation near pickup remains in the next 24 hours, within opening hours.");
            script.AppendLine("-- Demo passwords: admin@motorent.vn = Admin@123; all sample customers = Khach@123.");
            script.AppendLine("-- Regenerate: dotnet run --project tools/MotoRent.DbTools -- export");
            script.AppendLine("SET XACT_ABORT ON;").AppendLine("GO").AppendLine(schema);
            script.AppendLine("-- BEGIN GENERATED DEMO DATA");
            script.AppendLine("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;");
            script.AppendLine("BEGIN TRY").AppendLine("    BEGIN TRANSACTION;");
            script.Append("    IF ").AppendLine(string.Join("\n       AND ", Tables.Select(table =>
                $"NOT EXISTS (SELECT 1 FROM [dbo].{Quote(table)} WITH (UPDLOCK, HOLDLOCK))")));
            script.AppendLine("    BEGIN");
            script.AppendLine("        DECLARE @SeedNow datetime2(7) = CONVERT(datetime2(7), SWITCHOFFSET(SYSDATETIMEOFFSET(), '+07:00'));");
            script.AppendLine("        DECLARE @SeedBaseDate datetime2(7) = CONVERT(date, @SeedNow);");
            // The clock-sensitive cancellation scenario must be recalculated, not merely shifted by date.
            // This follows DbInitializer's nearPickup rule (now + 2h, adjusted to 07:00-21:00).
            script.AppendLine("        DECLARE @NearPickup datetime2(7) = DATEADD(HOUR, 2, @SeedNow);");
            script.AppendLine("        IF CONVERT(time, @NearPickup) < CAST('07:00' AS time)");
            script.AppendLine("            SET @NearPickup = DATEADD(HOUR, 7, CONVERT(datetime2(7), CONVERT(date, @NearPickup)));");
            script.AppendLine("        ELSE IF CONVERT(time, @NearPickup) > CAST('21:00' AS time)");
            script.AppendLine("            SET @NearPickup = DATEADD(HOUR, 7, DATEADD(DAY, 1, CONVERT(datetime2(7), CONVERT(date, @NearPickup))));");
            foreach (var table in tables)
            {
                if (table.Rows.Count == 0) continue;
                var tableName = $"[dbo].{Quote(table.Name)}";
                var identity = table.Columns.Any(column => column.Identity);
                if (identity) script.AppendLine($"        SET IDENTITY_INSERT {tableName} ON;");
                foreach (var row in table.Rows)
                {
                    var id = (int)row[Array.FindIndex(table.Columns, column => column.Name == "Id")]!;
                    var values = row.Select((value, index) => clockRelativeValues.TryGetValue((table.Name, id, table.Columns[index].Name), out var expression)
                        ? expression : SqlLiteral(value, table.Columns[index].Name, sourceDay));
                    script.AppendLine($"        INSERT INTO {tableName} ({string.Join(", ", table.Columns.Select(column => Quote(column.Name)))}) VALUES ({string.Join(", ", values)});");
                }
                if (identity) script.AppendLine($"        SET IDENTITY_INSERT {tableName} OFF;");
            }
            script.AppendLine("        PRINT N'MotoRent: inserted demo data (31 users, 4 types, 20 vehicles, 60 orders, 20 FAQs).';");
            script.AppendLine("    END").AppendLine("    ELSE");
            script.AppendLine("        PRINT N'MotoRent: existing application data detected; demo seeding skipped.';");
            script.AppendLine("    COMMIT TRANSACTION;").AppendLine("END TRY").AppendLine("BEGIN CATCH");
            script.AppendLine("    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;");
            // IDENTITY_INSERT is a session setting and can survive transaction rollback.
            foreach (var table in tables.Where(table => table.Columns.Any(column => column.Identity)))
                script.AppendLine($"    SET IDENTITY_INSERT [dbo].{Quote(table.Name)} OFF;");
            script.AppendLine("    SET TRANSACTION ISOLATION LEVEL READ COMMITTED;");
            script.AppendLine("    THROW;").AppendLine("END CATCH;");
            script.AppendLine("SET TRANSACTION ISOLATION LEVEL READ COMMITTED;").AppendLine("GO");
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            await File.WriteAllTextAsync(output, script.ToString(), new UTF8Encoding(false));
            Console.WriteLine($"Exported {tables.Sum(table => table.Rows.Count)} demo rows across {tables.Count} tables to {output}.");
        }
        finally { await DropTemporaryDatabaseAsync(server, database); }
    }

    private static Dictionary<(string Table, int Id, string Column), string> ClockRelativeValues(List<TableData> tables)
    {
        var values = new Dictionary<(string Table, int Id, string Column), string>();
        var orders = tables.Single(table => table.Name == "RentalOrders");
        var requests = tables.Single(table => table.Name == "CancelRequests");
        object Cell(TableData table, object?[] row, string column) =>
            row[Array.FindIndex(table.Columns, item => item.Name == column)]!;

        foreach (var request in requests.Rows.Where(row => (int)Cell(requests, row, "Status") == (int)CancelRequestStatus.Pending))
        {
            var orderId = (int)Cell(requests, request, "RentalOrderId");
            var order = orders.Rows.Single(row => (int)Cell(orders, row, "Id") == orderId);
            if ((int)Cell(orders, order, "Status") != (int)RentalOrderStatus.Confirmed) continue;

            // Both pending cancellation requests are made 40 minutes before DbInitializer's now.
            values[(requests.Name, (int)Cell(requests, request, "Id"), "RequestedAt")] = "DATEADD(MINUTE, -40, @SeedNow)";
            if (!(bool)Cell(requests, request, "IsWithin24Hours")) continue;
            var duration = (DateTime)Cell(orders, order, "ReturnExpectedAt") - (DateTime)Cell(orders, order, "PickupExpectedAt");
            values[(orders.Name, orderId, "PickupExpectedAt")] = "@NearPickup";
            values[(orders.Name, orderId, "ReturnExpectedAt")] = $"DATEADD(NANOSECOND, {duration.Ticks % TimeSpan.TicksPerSecond * 100}, DATEADD(SECOND, {duration.Seconds + duration.Minutes * 60 + duration.Hours * 3600}, DATEADD(DAY, {duration.Days}, @NearPickup)))";
        }
        return values;
    }

    private static string SqlLiteral(object? value, string columnName, DateTime sourceDay)
    {
        if (value is null or DBNull) return "NULL";
        if (value is DateTime date)
        {
            var days = (date.Date - sourceDay).Days;
            var seconds = (int)date.TimeOfDay.TotalSeconds;
            var nanos = (date.Ticks % TimeSpan.TicksPerSecond) * 100;
            return $"DATEADD(NANOSECOND, {nanos}, DATEADD(SECOND, {seconds}, DATEADD(DAY, {days}, @SeedBaseDate)))";
        }
        if (value is string text)
        {
            if (columnName == "OrderCode" && Regex.IsMatch(text, @"^MR-\d{8}-\d{4}$"))
            {
                var orderDate = DateTime.ParseExact(text.Substring(3, 8), "yyyyMMdd", CultureInfo.InvariantCulture);
                return $"N'MR-' + CONVERT(char(8), DATEADD(DAY, {(orderDate - sourceDay).Days}, @SeedBaseDate), 112) + {TextLiteral(text[11..])}";
            }
            return TextLiteral(text);
        }
        if (value is bool boolean) return boolean ? "1" : "0";
        if (value is byte[] bytes) return "0x" + Convert.ToHexString(bytes);
        return value is IFormattable number
            ? number.ToString(null, CultureInfo.InvariantCulture)
            : throw new NotSupportedException($"Cannot export value type {value.GetType().Name}.");
    }

    private static string TextLiteral(string text) => "N'" + text.Replace("'", "''") + "'";
    private static string Quote(string identifier) => "[" + identifier.Replace("]", "]]") + "]";

    private static async Task<List<TableData>> SnapshotAsync(string server, string database)
    {
        var result = new List<TableData>();
        await using var connection = new SqlConnection(ConnectionString(server, database));
        await connection.OpenAsync();
        foreach (var table in Tables)
        {
            var columns = new List<Column>();
            await using (var metadata = connection.CreateCommand())
            {
                metadata.CommandText = "SELECT name, is_identity FROM sys.columns WHERE object_id = OBJECT_ID(@table) AND is_computed = 0 AND system_type_id <> 189 ORDER BY column_id";
                metadata.Parameters.AddWithValue("@table", $"dbo.{table}");
                await using var reader = await metadata.ExecuteReaderAsync();
                while (await reader.ReadAsync()) columns.Add(new Column(reader.GetString(0), reader.GetBoolean(1)));
            }
            if (columns.Count == 0) throw new InvalidOperationException($"No exportable columns in {table}.");
            var rows = new List<object?[]>();
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = $"SELECT {string.Join(", ", columns.Select(column => Quote(column.Name)))} FROM [dbo].{Quote(table)} ORDER BY [Id]";
                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var row = new object[columns.Count];
                    reader.GetValues(row);
                    rows.Add(row);
                }
            }
            result.Add(new TableData(table, columns.ToArray(), rows));
        }
        return result;
    }

    private static object[] Fingerprints(IEnumerable<TableData> tables) => tables.Select(table => (object)new
    {
        table = table.Name,
        rows = table.Rows.Count,
        sha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(table.Rows))))
    }).ToArray();

    private static async Task VerifyBackupAsync(string server, string output, string backupDirectory)
    {
        var host = server.Split('\\')[0];
        if (host is not ("." or "(local)" or "localhost")
            && !string.Equals(host, Environment.MachineName, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Backup verification requires the local SQL Server so temporary backup cleanup can be verified.");
        var source = $"MotoRent_Backup_{Guid.NewGuid():N}";
        var destination = $"MotoRent_Restore_{Guid.NewGuid():N}";
        string? backupFile = null;
        var backupCleanupRequired = false;
        var backupRemoved = false;
        var databasesRemoved = new HashSet<string>();
        object? evidence = null;
        var failures = new List<Exception>();
        try
        {
            // Use a caller-accessible directory so the caller can verify deletion; the SQL service
            // must also have write access here. Never change ACLs or SQL Server configuration.
            Directory.CreateDirectory(backupDirectory);
            backupFile = Path.Combine(backupDirectory, source + ".bak");
            RequireFileMissing(backupFile);
            using (var probe = new FileStream(backupFile, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                backupCleanupRequired = true;
                backupRemoved = false;
            }
            File.Delete(backupFile);
            RequireFileMissing(backupFile);
            await SeedAsync(server, source);
            var before = await SnapshotAsync(server, source);
            await using var master = new SqlConnection(ConnectionString(server, "master"));
            await master.OpenAsync();
            var dataDirectory = await ServerDirectoryAsync(master, "InstanceDefaultDataPath");
            var logDirectory = await ServerDirectoryAsync(master, "InstanceDefaultLogPath");
            RequireFileMissing(backupFile);

            // A failed BACKUP may still leave a partial file that must be removed.
            await ExecuteAsync(master, $"BACKUP DATABASE {Quote(source)} TO DISK = @file WITH COPY_ONLY, CHECKSUM, NAME = N'MotoRent verification backup'", ("@file", backupFile));
            await ExecuteAsync(master, "RESTORE VERIFYONLY FROM DISK = @file WITH CHECKSUM", ("@file", backupFile));

            var logicalFiles = new List<(string Name, string Type)>();
            await using (var fileList = master.CreateCommand())
            {
                fileList.CommandText = "RESTORE FILELISTONLY FROM DISK = @file";
                fileList.Parameters.AddWithValue("@file", backupFile);
                await using var reader = await fileList.ExecuteReaderAsync();
                while (await reader.ReadAsync()) logicalFiles.Add((reader.GetString(0), reader.GetString(2)));
            }
            if (logicalFiles.Count != 2 || logicalFiles.Count(file => file.Type == "D") != 1 || logicalFiles.Count(file => file.Type == "L") != 1)
                throw new InvalidOperationException("Expected one data file and one log file in the generated test backup.");
            var dataFile = Path.Combine(dataDirectory, destination + ".mdf");
            var logFile = Path.Combine(logDirectory, destination + "_log.ldf");
            RequireFileMissing(dataFile);
            RequireFileMissing(logFile);
            var restoreSql = $"IF DB_ID({TextLiteral(destination)}) IS NOT NULL THROW 50002, 'Refusing to overwrite an existing restore database.', 1; " +
                $"RESTORE DATABASE {Quote(destination)} FROM DISK = @file WITH CHECKSUM, MOVE {TextLiteral(logicalFiles.Single(file => file.Type == "D").Name)} TO @data, " +
                $"MOVE {TextLiteral(logicalFiles.Single(file => file.Type == "L").Name)} TO @log, RECOVERY";
            await ExecuteAsync(master, restoreSql, ("@file", backupFile), ("@data", dataFile), ("@log", logFile));
            await using (var checkDb = master.CreateCommand())
            {
                checkDb.CommandText = $"DBCC CHECKDB ({Quote(destination)}) WITH NO_INFOMSGS, ALL_ERRORMSGS, TABLERESULTS";
                checkDb.CommandTimeout = 120;
                await using var reader = await checkDb.ExecuteReaderAsync();
                do
                {
                    if (await reader.ReadAsync()) throw new InvalidOperationException("DBCC CHECKDB returned an error row.");
                } while (await reader.NextResultAsync());
            }
            var after = await SnapshotAsync(server, destination);
            var sourceFingerprints = JsonSerializer.Serialize(Fingerprints(before));
            var destinationFingerprints = JsonSerializer.Serialize(Fingerprints(after));
            if (sourceFingerprints != destinationFingerprints)
                throw new InvalidOperationException("Restored table counts/data do not match the source database.");
            await using var restoredDb = new MotoRentDbContext(Options(server, destination));
            evidence = new
            {
                verifiedAt = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)),
                sourceDatabase = source, restoredDatabase = destination,
                backupOptions = "COPY_ONLY, CHECKSUM", verifyOnly = true, checkDb = true,
                allTenTablesMatch = true, tables = Fingerprints(after),
                appliedMigrations = await restoredDb.Database.GetAppliedMigrationsAsync()
            };
        }
        catch (Exception error)
        {
            failures.Add(error);
        }
        finally
        {
            // Each resource gets a cleanup attempt even if another resource cannot be removed.
            foreach (var database in new[] { destination, source })
            {
                try
                {
                    await DropTemporaryDatabaseAsync(server, database);
                    databasesRemoved.Add(database);
                }
                catch (Exception error) { failures.Add(new IOException($"Could not verify cleanup of temporary database {database}.", error)); }
            }
            if (backupCleanupRequired)
            {
                try
                {
                    var resolvedFile = Path.GetFullPath(backupFile!);
                    if (!string.Equals(Path.GetDirectoryName(resolvedFile), Path.GetFullPath(backupDirectory).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
                        || Path.GetFileName(resolvedFile) != source + ".bak")
                        throw new InvalidOperationException("Backup cleanup path failed verification.");
                    File.Delete(resolvedFile);
                    RequireFileMissing(resolvedFile);
                    backupRemoved = true;
                }
                catch (Exception error) { failures.Add(new IOException($"Could not verify cleanup of temporary backup {backupFile}.", error)); }
            }
        }
        if (evidence is null && failures.Count == 0) failures.Add(new InvalidOperationException("Backup verification did not complete."));
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        await File.WriteAllTextAsync(output, JsonSerializer.Serialize(new
        {
            completedAt = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)),
            succeeded = failures.Count == 0, verification = evidence,
            temporaryDatabasesRemoved = databasesRemoved.Count == 2, temporaryBackupRemoved = backupRemoved,
            temporaryBackupPath = backupFile,
            failures = failures.Select(error => new { type = error.GetType().Name, message = error.Message, cause = error.GetBaseException().Message })
        }, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        if (failures.Count > 0) throw new AggregateException($"Backup verification or temporary resource cleanup failed. Failure evidence: {output}", failures);
        Console.WriteLine($"Backup/restore verified: all 10 application tables match, CHECKDB passed, test databases and backup removed. Evidence: {output}");
    }

    private static void RequireFileMissing(string path)
    {
        try { File.GetAttributes(path); }
        catch (FileNotFoundException) { return; }
        catch (DirectoryNotFoundException) { return; }
        // Unlike File.Exists, permission/I/O failures propagate instead of being treated as absence.
        throw new IOException($"Expected the generated temporary file to be absent: {path}");
    }

    private static async Task<string> ServerDirectoryAsync(SqlConnection connection, string property)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT CONVERT(nvarchar(4000), SERVERPROPERTY(@property))";
        command.Parameters.AddWithValue("@property", property);
        var value = Convert.ToString(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
        return !string.IsNullOrWhiteSpace(value) ? value : throw new InvalidOperationException($"SQL Server does not expose {property}.");
    }

    private static async Task ExecuteAsync(SqlConnection connection, string sql, params (string Name, string Value)[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 120;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }

    private static void RequireTemporaryDatabase(string database)
    {
        if (!Regex.IsMatch(database, @"^MotoRent_(Export|Backup|Restore)_[a-f0-9]{32}$"))
            throw new InvalidOperationException("Only a generated temporary database may be created or removed.");
    }

    private static async Task DropTemporaryDatabaseAsync(string server, string database)
    {
        RequireTemporaryDatabase(database);
        await using var master = new SqlConnection(ConnectionString(server, "master"));
        await master.OpenAsync();
        await ExecuteAsync(master, $"IF DB_ID(@name) IS NOT NULL BEGIN ALTER DATABASE {Quote(database)} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE {Quote(database)}; END", ("@name", database));
        await using var check = master.CreateCommand();
        check.CommandText = "SELECT DB_ID(@name)";
        check.Parameters.AddWithValue("@name", database);
        if (await check.ExecuteScalarAsync() is not (null or DBNull))
            throw new IOException($"Temporary database still exists after cleanup: {database}");
    }
}
