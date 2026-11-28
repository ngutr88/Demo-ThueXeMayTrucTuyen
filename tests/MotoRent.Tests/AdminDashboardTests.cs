using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Implementations;

namespace MotoRent.Tests;

public class AdminDashboardTests
{
    private static MotoRentDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<MotoRentDbContext>()
            .UseInMemoryDatabase($"MotoRent_DashboardTests_{Guid.NewGuid():N}")
            .Options;
        return new MotoRentDbContext(options);
    }

    private static ReportService CreateReportService(MotoRentDbContext db)
    {
        var policy = Options.Create(new RentalPolicyOptions
        {
            NoShowGraceHours = 2,
            LateReturnGraceMinutes = 30
        });
        return new ReportService(db, policy);
    }

    [Theory]
    [InlineData(0, "0 phút")]
    [InlineData(29, "29 phút")]
    [InlineData(40, "40 phút")]
    [InlineData(60, "1 giờ")]
    [InlineData(985, "16 giờ 25 phút")]
    [InlineData(1440, "1 ngày")]
    [InlineData(1440 + 60 + 25, "1 ngày 1 giờ 25 phút")]
    [InlineData(2 * 1440 + 8 * 60 + 25, "2 ngày 8 giờ 25 phút")]
    [InlineData(-1, "")]
    [InlineData(-56, "")]
    [InlineData(-1440, "")]
    public void FormatDuration_FormatsIntegerMinutesCorrectly_AndRejectsNegative(int totalMinutes, string expected)
    {
        string actual = VietnamTime.FormatDuration(totalMinutes);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task CountAvailableVehiclesRightNow_RespectsOverlapAndHalfOpenBoundaryAt10Am()
    {
        await using var db = CreateInMemoryDb();
        var service = CreateReportService(db);

        var now = new DateTime(2026, 11, 28, 10, 0, 0);
        var vt = new VehicleType { Name = "Xe tay ga", DefaultDeposit = 2_000_000m, IsActive = true };
        var customer = new User { FullName = "Khách Test", Email = "khach@test.vn", PhoneNumber = "0913000111", PasswordHash = "hash" };
        db.VehicleTypes.Add(vt);
        db.Users.Add(customer);
        await db.SaveChangesAsync();

        Vehicle MakeVehicle(string plate, VehicleStatus status = VehicleStatus.Available) => new()
        {
            VehicleTypeId = vt.Id,
            LicensePlate = plate,
            Brand = "Honda",
            ModelName = "Vision",
            ManufactureYear = 2025,
            Color = "Trắng",
            DailyPrice = 150_000m,
            DepositAmount = 2_000_000m,
            Status = status
        };

        var vFreeNoOrders = MakeVehicle("20B1-000.01");
        var vFreePendingOnly = MakeVehicle("20B1-000.02");
        var vFreeEndedAt10 = MakeVehicle("20B1-000.03");     // Confirmed [08:00, 10:00) -> trả đúng 10:00 => TRỐNG lúc 10:00
        var vBusyStartsAt10 = MakeVehicle("20B1-000.04");    // Confirmed [10:00, 12:00) -> bắt đầu lúc 10:00 => BẬN lúc 10:00
        var vBusyInProgress = MakeVehicle("20B1-000.05");    // InProgress [08:00, 14:00) => BẬN
        var vBusyOverdueInProg = MakeVehicle("20B1-000.06"); // InProgress quá hạn trả [26/11, 27/11), chưa trả => BẬN
        var vMaintenance = MakeVehicle("20B1-000.07", VehicleStatus.Maintenance);
        var vRetired = MakeVehicle("20B1-000.08", VehicleStatus.Retired);

        db.Vehicles.AddRange(
            vFreeNoOrders,
            vFreePendingOnly,
            vFreeEndedAt10,
            vBusyStartsAt10,
            vBusyInProgress,
            vBusyOverdueInProg,
            vMaintenance,
            vRetired);
        await db.SaveChangesAsync();

        RentalOrder MakeOrder(string code, int vehicleId, DateTime pickup, DateTime ret, RentalOrderStatus status) => new()
        {
            OrderCode = code,
            UserId = customer.Id,
            VehicleId = vehicleId,
            PickupExpectedAt = pickup,
            ReturnExpectedAt = ret,
            RentalDays = 1,
            UnitPriceSnapshot = 150_000m,
            ExpectedRentalAmount = 150_000m,
            RequiredDeposit = 2_000_000m,
            Status = status,
            CreatedAt = now.AddHours(-3)
        };

        db.RentalOrders.AddRange(
            MakeOrder("MR-20261128-2001", vFreePendingOnly.Id, now.AddHours(-1), now.AddHours(5), RentalOrderStatus.Pending),
            MakeOrder("MR-20261128-2002", vFreeEndedAt10.Id, now.Date.AddHours(8), now.Date.AddHours(10), RentalOrderStatus.Confirmed),
            MakeOrder("MR-20261128-2003", vBusyStartsAt10.Id, now.Date.AddHours(10), now.Date.AddHours(12), RentalOrderStatus.Confirmed),
            MakeOrder("MR-20261128-2004", vBusyInProgress.Id, now.Date.AddHours(8), now.Date.AddHours(14), RentalOrderStatus.InProgress),
            MakeOrder("MR-20261128-2005", vBusyOverdueInProg.Id, now.AddDays(-2), now.AddDays(-1), RentalOrderStatus.InProgress));
        await db.SaveChangesAsync();

        int availableRightNow = await service.CountAvailableVehiclesRightNowAsync(now);

        // Chỉ 3 xe trống ngay lúc 10:00: vFreeNoOrders, vFreePendingOnly, vFreeEndedAt10
        Assert.Equal(3, availableRightNow);
    }

    [Fact]
    public async Task GetPendingOrdersWithConflicts_DetectsCompetitionAndActiveConflict_Ignores10AmBoundaryTouch_AndSortsByPickupAsc()
    {
        await using var db = CreateInMemoryDb();
        var service = CreateReportService(db);

        var now = new DateTime(2026, 11, 28, 8, 0, 0);
        var vt = new VehicleType { Name = "Xe số", DefaultDeposit = 1_000_000m, IsActive = true };
        var customer = new User { FullName = "Lê Hoàng Nam", Email = "nam@test.vn", PhoneNumber = "0913000003", PasswordHash = "hash" };
        db.VehicleTypes.Add(vt);
        db.Users.Add(customer);
        await db.SaveChangesAsync();

        var vCompete = new Vehicle { VehicleTypeId = vt.Id, LicensePlate = "20B1-101.12", Brand = "Honda", ModelName = "Wave Alpha 110", ManufactureYear = 2025, Color = "Đen", DailyPrice = 100_000m, DepositAmount = 1_000_000m, Status = VehicleStatus.Available };
        var vBooked = new Vehicle { VehicleTypeId = vt.Id, LicensePlate = "20B1-202.22", Brand = "Honda", ModelName = "Blade 110", ManufactureYear = 2025, Color = "Đỏ", DailyPrice = 110_000m, DepositAmount = 1_000_000m, Status = VehicleStatus.Available };
        var vBoundary = new Vehicle { VehicleTypeId = vt.Id, LicensePlate = "20B1-303.33", Brand = "Yamaha", ModelName = "Sirius", ManufactureYear = 2025, Color = "Xanh", DailyPrice = 110_000m, DepositAmount = 1_000_000m, Status = VehicleStatus.Available };
        var vManyCompete = new Vehicle { VehicleTypeId = vt.Id, LicensePlate = "20B1-404.44", Brand = "Honda", ModelName = "Future 125", ManufactureYear = 2025, Color = "Trắng", DailyPrice = 130_000m, DepositAmount = 1_500_000m, Status = VehicleStatus.Available };
        db.Vehicles.AddRange(vCompete, vBooked, vBoundary, vManyCompete);
        await db.SaveChangesAsync();

        RentalOrder AddOrder(string code, int vehicleId, DateTime pickup, DateTime ret, RentalOrderStatus status, DateTime createdAt) => new()
        {
            OrderCode = code,
            UserId = customer.Id,
            VehicleId = vehicleId,
            PickupExpectedAt = pickup,
            ReturnExpectedAt = ret,
            RentalDays = 2,
            UnitPriceSnapshot = 100_000m,
            ExpectedRentalAmount = 200_000m,
            RequiredDeposit = 1_000_000m,
            Status = status,
            CreatedAt = createdAt
        };

        // 1) Trường hợp tiếp giáp mốc 10:00 = KHÔNG trùng:
        // Đơn Confirmed [08:00, 10:00) ngày 28/11, đơn Pending #1090 [10:00, 18:00) ngày 28/11 (nhận hôm nay, gần nhất!)
        // Đơn Pending khác #1091 [18:00, 20:00) ngày 28/11 -> tiếp giáp mốc 18:00 cũng KHÔNG trùng!
        db.RentalOrders.AddRange(
            AddOrder("MR-20261128-1089", vBoundary.Id, new DateTime(2026, 11, 28, 8, 0, 0), new DateTime(2026, 11, 28, 10, 0, 0), RentalOrderStatus.Confirmed, now.AddHours(-5)),
            AddOrder("MR-20261128-1090", vBoundary.Id, new DateTime(2026, 11, 28, 10, 0, 0), new DateTime(2026, 11, 28, 18, 0, 0), RentalOrderStatus.Pending, now.AddMinutes(-80)),
            AddOrder("MR-20261128-1091", vBoundary.Id, new DateTime(2026, 11, 28, 18, 0, 0), new DateTime(2026, 11, 28, 20, 0, 0), RentalOrderStatus.Pending, now.AddMinutes(-40)));

        // 2) Trường hợp xung đột với đơn Confirmed ("Xe đã kín lịch"):
        db.RentalOrders.AddRange(
            AddOrder("MR-20261128-1092", vBooked.Id, new DateTime(2026, 11, 29, 8, 0, 0), new DateTime(2026, 11, 30, 18, 0, 0), RentalOrderStatus.Confirmed, now.AddDays(-1)),
            AddOrder("MR-20261128-1093", vBooked.Id, new DateTime(2026, 11, 29, 10, 0, 0), new DateTime(2026, 12, 1, 10, 0, 0), RentalOrderStatus.Pending, now.AddMinutes(-50)));

        // 3) Trường hợp cạnh tranh 2 đơn Pending (#1044 & #1045 trên 20B1-101.12 khung 03–05/12, tạo mới nhất nhưng lịch xa hơn):
        db.RentalOrders.AddRange(
            AddOrder("MR-20261127-1044", vCompete.Id, new DateTime(2026, 12, 3, 8, 0, 0), new DateTime(2026, 12, 5, 8, 0, 0), RentalOrderStatus.Pending, now.AddMinutes(-20)),
            AddOrder("MR-20261127-1045", vCompete.Id, new DateTime(2026, 12, 3, 8, 0, 0), new DateTime(2026, 12, 5, 8, 0, 0), RentalOrderStatus.Pending, now.AddMinutes(-10)));

        // 4) Trường hợp > 2 đơn Pending cạnh tranh (tối đa 2 mã + "+n"):
        db.RentalOrders.AddRange(
            AddOrder("MR-20261128-1101", vManyCompete.Id, new DateTime(2026, 12, 6, 8, 0, 0), new DateTime(2026, 12, 7, 8, 0, 0), RentalOrderStatus.Pending, now.AddMinutes(-35)),
            AddOrder("MR-20261128-1102", vManyCompete.Id, new DateTime(2026, 12, 6, 9, 0, 0), new DateTime(2026, 12, 7, 9, 0, 0), RentalOrderStatus.Pending, now.AddMinutes(-30)),
            AddOrder("MR-20261128-1103", vManyCompete.Id, new DateTime(2026, 12, 6, 10, 0, 0), new DateTime(2026, 12, 7, 10, 0, 0), RentalOrderStatus.Pending, now.AddMinutes(-25)),
            AddOrder("MR-20261128-1104", vManyCompete.Id, new DateTime(2026, 12, 6, 11, 0, 0), new DateTime(2026, 12, 7, 11, 0, 0), RentalOrderStatus.Pending, now.AddMinutes(-15)));

        await db.SaveChangesAsync();

        var items = await service.GetPendingOrdersWithConflictsAsync(take: 10, asOfNow: now);

        // Sắp xếp tăng dần theo PickupExpectedAt (đơn 10:00 hôm nay đứng đầu dù tạo trước)
        Assert.Equal("MR-20261128-1090", items[0].OrderCode);
        Assert.Equal("Nhận hôm nay", items[0].PickupRelativeText);
        Assert.Equal("Đã chờ 1 giờ 20 phút", items[0].WaitingDurationText);

        // Tiếp giáp mốc 10:00 và 18:00 KHÔNG bị báo trùng lịch hay kín lịch
        Assert.False(items[0].HasActiveScheduleConflict);
        Assert.Empty(items[0].CompetingPendingShortCodes);
        Assert.Equal(string.Empty, items[0].CompetingPendingBadgeText);

        var order1093 = items.Single(x => x.OrderCode == "MR-20261128-1093");
        Assert.True(order1093.HasActiveScheduleConflict);

        var order1044 = items.Single(x => x.OrderCode == "MR-20261127-1044");
        var order1045 = items.Single(x => x.OrderCode == "MR-20261127-1045");
        Assert.Equal("Trùng lịch với #1045", order1044.CompetingPendingBadgeText);
        Assert.Equal("Trùng lịch với #1044", order1045.CompetingPendingBadgeText);

        var order1101 = items.Single(x => x.OrderCode == "MR-20261128-1101");
        Assert.Equal(3, order1101.TotalCompetingPendingCount);
        Assert.Equal(2, order1101.CompetingPendingShortCodes.Count);
        Assert.Equal("Trùng lịch với #1102, #1103 +1", order1101.CompetingPendingBadgeText);
    }

    [Fact]
    public async Task GetTodayTomorrowSchedule_FiltersExactTwoDayWindow_AndDeduplicatesUrgentCount()
    {
        await using var db = CreateInMemoryDb();
        var service = CreateReportService(db);

        var now = new DateTime(2026, 11, 28, 23, 30, 0);
        var vt = new VehicleType { Name = "Xe tay ga", DefaultDeposit = 2_000_000m, IsActive = true };
        var customer = new User { FullName = "Lương Tuấn Kiệt", Email = "kiet@test.vn", PhoneNumber = "0913000017", PasswordHash = "hash" };
        db.VehicleTypes.Add(vt);
        db.Users.Add(customer);
        await db.SaveChangesAsync();

        var vehicle = new Vehicle
        {
            VehicleTypeId = vt.Id,
            LicensePlate = "20B1-105.60",
            Brand = "Honda",
            ModelName = "Blade 110",
            ManufactureYear = 2025,
            Color = "Đỏ",
            DailyPrice = 120_000m,
            DepositAmount = 1_000_000m,
            Status = VehicleStatus.Available
        };
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync();

        // Đơn #1035: Confirmed nhận hôm nay 07:00 (quá hạn nhận > 2h) VÀ có CancelRequest Pending
        var order1035 = new RentalOrder
        {
            OrderCode = "MR-20261126-1035",
            UserId = customer.Id,
            VehicleId = vehicle.Id,
            PickupExpectedAt = new DateTime(2026, 11, 28, 7, 0, 0),
            ReturnExpectedAt = new DateTime(2026, 11, 29, 7, 0, 0),
            RentalDays = 1,
            UnitPriceSnapshot = 120_000m,
            ExpectedRentalAmount = 120_000m,
            RequiredDeposit = 1_000_000m,
            Status = RentalOrderStatus.Confirmed,
            CreatedAt = now.AddDays(-2)
        };

        // Đơn nhận ngày mai 09:00 -> thuộc khu hôm nay/ngày mai
        var orderTomorrowPickup = new RentalOrder
        {
            OrderCode = "MR-20261127-1037",
            UserId = customer.Id,
            VehicleId = vehicle.Id,
            PickupExpectedAt = new DateTime(2026, 11, 29, 9, 0, 0),
            ReturnExpectedAt = new DateTime(2026, 11, 30, 9, 0, 0),
            RentalDays = 1,
            UnitPriceSnapshot = 120_000m,
            ExpectedRentalAmount = 120_000m,
            RequiredDeposit = 1_000_000m,
            Status = RentalOrderStatus.Confirmed,
            CreatedAt = now.AddDays(-1)
        };

        // Đơn nhận ngày kia (30/11 00:00) -> NGOÀI khung hôm nay/ngày mai
        var orderDayAfterPickup = new RentalOrder
        {
            OrderCode = "MR-20261127-1039",
            UserId = customer.Id,
            VehicleId = vehicle.Id,
            PickupExpectedAt = new DateTime(2026, 11, 30, 0, 0, 0),
            ReturnExpectedAt = new DateTime(2026, 12, 1, 8, 0, 0),
            RentalDays = 2,
            UnitPriceSnapshot = 120_000m,
            ExpectedRentalAmount = 240_000m,
            RequiredDeposit = 1_000_000m,
            Status = RentalOrderStatus.Confirmed,
            CreatedAt = now.AddDays(-1)
        };

        // Đơn InProgress trả ngày mai 17:00 -> thuộc cột Nhận xe về hôm nay/ngày mai
        var orderTomorrowReturn = new RentalOrder
        {
            OrderCode = "MR-20261127-1030",
            UserId = customer.Id,
            VehicleId = vehicle.Id,
            PickupExpectedAt = new DateTime(2026, 11, 27, 8, 0, 0),
            PickupActualAt = new DateTime(2026, 11, 27, 8, 5, 0),
            ReturnExpectedAt = new DateTime(2026, 11, 29, 17, 0, 0),
            RentalDays = 3,
            UnitPriceSnapshot = 120_000m,
            ExpectedRentalAmount = 360_000m,
            RequiredDeposit = 1_000_000m,
            Status = RentalOrderStatus.InProgress,
            CreatedAt = now.AddDays(-2)
        };

        // Đơn InProgress trả hôm qua -> KHÔNG thuộc hôm nay/ngày mai (nhưng thuộc Quá hạn trả)
        var orderOverdueReturn = new RentalOrder
        {
            OrderCode = "MR-20261124-1029",
            UserId = customer.Id,
            VehicleId = vehicle.Id,
            PickupExpectedAt = new DateTime(2026, 11, 24, 15, 0, 0),
            PickupActualAt = new DateTime(2026, 11, 24, 15, 0, 0),
            ReturnExpectedAt = new DateTime(2026, 11, 26, 15, 0, 0),
            RentalDays = 2,
            UnitPriceSnapshot = 120_000m,
            ExpectedRentalAmount = 240_000m,
            RequiredDeposit = 1_000_000m,
            Status = RentalOrderStatus.InProgress,
            CreatedAt = now.AddDays(-4)
        };

        db.RentalOrders.AddRange(order1035, orderTomorrowPickup, orderDayAfterPickup, orderTomorrowReturn, orderOverdueReturn);
        await db.SaveChangesAsync();

        db.CancelRequests.Add(new CancelRequest
        {
            RentalOrderId = order1035.Id,
            Reason = "Lịch học thay đổi đột xuất",
            IsWithin24Hours = true,
            Status = CancelRequestStatus.Pending,
            RequestedAt = now.AddHours(-5)
        });
        await db.SaveChangesAsync();

        var schedule = await service.GetTodayTomorrowScheduleAsync(take: 5, asOfNow: now);
        Assert.Equal(2, schedule.TotalPickups);
        Assert.Equal(new[] { "MR-20261126-1035", "MR-20261127-1037" }, schedule.Pickups.Select(p => p.OrderCode).ToArray());
        Assert.True(schedule.Pickups[0].IsToday);
        Assert.False(schedule.Pickups[1].IsToday);

        Assert.Equal(1, schedule.TotalReturns);
        Assert.Equal("MR-20261127-1030", schedule.Returns.Single().OrderCode);

        var summary = await service.GetDashboardSummaryAsync(now);
        // #1035 xuất hiện cả ở OverdueNoShowOrders (1) và PendingCancelRequests (1), cộng thêm #1029 ở LateReturnOrders (1)
        // => Tổng khử trùng lặp UrgentActionTotalCount phải bằng 2 (không đếm trùng #1035 thành 3).
        Assert.Equal(1, summary.OverdueNoShowCount);
        Assert.Equal(1, summary.PendingCancelRequestsCount);
        Assert.Equal(1, summary.LateReturnOrdersCount);
        Assert.Equal(2, summary.UrgentActionTotalCount);

        var overdueItem = summary.OverdueNoShowOrders.Single();
        Assert.True(overdueItem.HasPendingCancelRequest);
        Assert.Equal("16 giờ 30 phút", overdueItem.OverdueDurationText);

        var lateItem = summary.LateReturnOrders.Single();
        Assert.Equal("2 ngày 8 giờ 30 phút", lateItem.OverdueDurationText);
        Assert.DoesNotContain("-", lateItem.OverdueDurationText);
    }
}
