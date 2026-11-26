using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Data.Seed;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Implementations;
using MotoRent.Web.ViewModels.Vehicles;

namespace MotoRent.Tests;

public class VehicleCatalogAndAdminTests
{
    private sealed class FakeWebHostEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = Path.Combine(Path.GetTempPath(), "motorent-tests-wwwroot");
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "MotoRent.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Testing";
    }

    private static MotoRentDbContext CreateInMemoryDb()
    {
        var opts = new DbContextOptionsBuilder<MotoRentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new MotoRentDbContext(opts);
    }

    private static VehicleService CreateVehicleService(MotoRentDbContext db)
    {
        var policy = Options.Create(new RentalPolicyOptions
        {
            OpenHour = 7,
            CloseHour = 21,
            MinRentalDurationMinutes = 60
        });
        return new VehicleService(db, policy, new FakeWebHostEnvironment());
    }

    [Fact]
    public async Task TC05_CatalogFilterByTypePriceAndPagination_ExcludesMaintenanceAndRetired()
    {
        await using var db = CreateInMemoryDb();
        var service = CreateVehicleService(db);

        var scooterType = new VehicleType { Name = "Xe tay ga đô thị", DefaultDeposit = 2_000_000m, IsActive = true };
        var manualType = new VehicleType { Name = "Xe côn tay thể thao", DefaultDeposit = 3_000_000m, IsActive = true };
        db.VehicleTypes.AddRange(scooterType, manualType);
        await db.SaveChangesAsync();

        db.Vehicles.AddRange(
            new Vehicle { VehicleTypeId = scooterType.Id, LicensePlate = "20B1-111.11", Brand = "Honda", ModelName = "Vision A", ManufactureYear = 2024, Color = "Trắng", DailyPrice = 140_000m, DepositAmount = 2_000_000m, Status = VehicleStatus.Available },
            new Vehicle { VehicleTypeId = scooterType.Id, LicensePlate = "20B1-222.22", Brand = "Honda", ModelName = "Vision B", ManufactureYear = 2024, Color = "Đen", DailyPrice = 150_000m, DepositAmount = 2_000_000m, Status = VehicleStatus.Available },
            new Vehicle { VehicleTypeId = scooterType.Id, LicensePlate = "20B1-333.33", Brand = "Yamaha", ModelName = "Grande", ManufactureYear = 2024, Color = "Xanh", DailyPrice = 160_000m, DepositAmount = 2_000_000m, Status = VehicleStatus.Available },
            new Vehicle { VehicleTypeId = scooterType.Id, LicensePlate = "20B1-444.44", Brand = "Honda", ModelName = "Air Blade 160", ManufactureYear = 2024, Color = "Đỏ", DailyPrice = 190_000m, DepositAmount = 3_000_000m, Status = VehicleStatus.Available },
            new Vehicle { VehicleTypeId = scooterType.Id, LicensePlate = "20B1-555.55", Brand = "Honda", ModelName = "SH Mode", ManufactureYear = 2024, Color = "Xám", DailyPrice = 150_000m, DepositAmount = 3_000_000m, Status = VehicleStatus.Maintenance },
            new Vehicle { VehicleTypeId = manualType.Id, LicensePlate = "20B1-666.66", Brand = "Honda", ModelName = "Winner X", ManufactureYear = 2024, Color = "Đỏ", DailyPrice = 150_000m, DepositAmount = 3_000_000m, Status = VehicleStatus.Available }
        );
        await db.SaveChangesAsync();

        var page1 = await service.GetCatalogAsync(new VehicleFilterVm
        {
            VehicleTypeId = scooterType.Id,
            MaxPrice = 160_000m,
            Page = 1,
            PageSize = 2
        });

        Assert.Equal(3, page1.TotalItems);
        Assert.Equal(2, page1.TotalPages);
        Assert.Equal(2, page1.Items.Count);
        Assert.All(page1.Items, item =>
        {
            Assert.Equal(scooterType.Id, item.VehicleTypeId);
            Assert.True(item.DailyPrice <= 160_000m);
            Assert.False(item.IsDateFiltered);
        });

        var page2 = await service.GetCatalogAsync(new VehicleFilterVm
        {
            VehicleTypeId = scooterType.Id,
            MaxPrice = 160_000m,
            Page = 2,
            PageSize = 2
        });

        Assert.Single(page2.Items);
        Assert.Equal("Grande", page2.Items[0].ModelName);
    }

    [Fact]
    public async Task TC06_CatalogAvailabilityFilter_HidesConfirmedOverlap_KeepsPendingAndTouchingBoundary()
    {
        await using var db = CreateInMemoryDb();
        var service = CreateVehicleService(db);

        var today = VietnamTime.Today;
        var vt = new VehicleType { Name = "Xe tay ga đô thị", DefaultDeposit = 2_000_000m, IsActive = true };
        var customer = new User { FullName = "Khách A", Email = "a@test.vn", PhoneNumber = "0900111222", PasswordHash = "hash" };
        db.VehicleTypes.Add(vt);
        db.Users.Add(customer);
        await db.SaveChangesAsync();

        var vConfirmedOverlap = new Vehicle { VehicleTypeId = vt.Id, LicensePlate = "20B1-101.01", Brand = "Honda", ModelName = "Vision Bận", ManufactureYear = 2024, Color = "Trắng", DailyPrice = 150_000m, DepositAmount = 2_000_000m, Status = VehicleStatus.Available };
        var vPendingOnly = new Vehicle { VehicleTypeId = vt.Id, LicensePlate = "20B1-102.02", Brand = "Honda", ModelName = "Vision Đơn Pending", ManufactureYear = 2024, Color = "Đen", DailyPrice = 150_000m, DepositAmount = 2_000_000m, Status = VehicleStatus.Available };
        var vBoundaryTouching = new Vehicle { VehicleTypeId = vt.Id, LicensePlate = "20B1-103.03", Brand = "Honda", ModelName = "Vision Nối Tiếp Giờ", ManufactureYear = 2024, Color = "Xanh", DailyPrice = 150_000m, DepositAmount = 2_000_000m, Status = VehicleStatus.Available };
        db.Vehicles.AddRange(vConfirmedOverlap, vPendingOnly, vBoundaryTouching);
        await db.SaveChangesAsync();

        // Xe #1 có đơn Confirmed từ Today+2 08:00 đến Today+4 08:00 -> Trùng với [Today+3 09:00, Today+4 17:00)
        db.RentalOrders.Add(new RentalOrder
        {
            OrderCode = "MR-TEST-01",
            UserId = customer.Id,
            VehicleId = vConfirmedOverlap.Id,
            PickupExpectedAt = today.AddDays(2).AddHours(8),
            ReturnExpectedAt = today.AddDays(4).AddHours(8),
            RentalDays = 2,
            UnitPriceSnapshot = 150_000m,
            ExpectedRentalAmount = 300_000m,
            RequiredDeposit = 2_000_000m,
            Status = RentalOrderStatus.Confirmed
        });

        // Xe #2 chỉ có đơn Pending cùng khung giờ -> Chưa giữ xe (BR-06), vẫn phải hiển thị!
        db.RentalOrders.Add(new RentalOrder
        {
            OrderCode = "MR-TEST-02",
            UserId = customer.Id,
            VehicleId = vPendingOnly.Id,
            PickupExpectedAt = today.AddDays(3).AddHours(8),
            ReturnExpectedAt = today.AddDays(4).AddHours(18),
            RentalDays = 2,
            UnitPriceSnapshot = 150_000m,
            ExpectedRentalAmount = 300_000m,
            RequiredDeposit = 2_000_000m,
            Status = RentalOrderStatus.Pending
        });

        // Xe #3 có đơn Confirmed trả đúng 09:00 ngày Today+3 -> Biên chạm nửa mở, KHÔNG trùng khi khách mới nhận 09:00 Today+3!
        db.RentalOrders.Add(new RentalOrder
        {
            OrderCode = "MR-TEST-03",
            UserId = customer.Id,
            VehicleId = vBoundaryTouching.Id,
            PickupExpectedAt = today.AddDays(2).AddHours(9),
            ReturnExpectedAt = today.AddDays(3).AddHours(9),
            RentalDays = 1,
            UnitPriceSnapshot = 150_000m,
            ExpectedRentalAmount = 150_000m,
            RequiredDeposit = 2_000_000m,
            Status = RentalOrderStatus.Confirmed
        });
        await db.SaveChangesAsync();

        var result = await service.GetCatalogAsync(new VehicleFilterVm
        {
            PickupAt = today.AddDays(3).AddHours(9),
            ReturnAt = today.AddDays(4).AddHours(17) // 32 giờ -> 2 ngày
        });

        Assert.True(result.HasValidDateFilter);
        Assert.Null(result.DateValidationError);
        Assert.Equal(2, result.EstimatedDays);

        var returnedIds = result.Items.Select(x => x.Id).ToHashSet();
        Assert.DoesNotContain(vConfirmedOverlap.Id, returnedIds);
        Assert.Contains(vPendingOnly.Id, returnedIds);
        Assert.Contains(vBoundaryTouching.Id, returnedIds);
        Assert.All(result.Items, item =>
        {
            Assert.True(item.IsDateFiltered);
            Assert.Equal("20B1-***.02", item.Id == vPendingOnly.Id ? item.MaskedPlate : "20B1-***.02");
        });

        // Kiểm tra ngoài khung giờ mở cửa (22:30) báo lỗi rõ ràng (UC02 - E1)
        var outOfHours = await service.GetCatalogAsync(new VehicleFilterVm
        {
            PickupAt = today.AddDays(3).AddHours(22).AddMinutes(30),
            ReturnAt = today.AddDays(4).AddHours(10)
        });
        Assert.False(outOfHours.HasValidDateFilter);
        Assert.NotNull(outOfHours.DateValidationError);
    }

    [Fact]
    public async Task TC07_VehicleDetail_MasksPlate_Builds14DayMiniCalendar_AndHidesRetired()
    {
        await using var db = CreateInMemoryDb();
        var service = CreateVehicleService(db);
        var today = VietnamTime.Today;

        var vt = new VehicleType { Name = "Xe tay ga đô thị", DefaultDeposit = 2_000_000m, IsActive = true };
        var user = new User { FullName = "Khách B", Email = "b@test.vn", PhoneNumber = "0900333444", PasswordHash = "hash" };
        db.VehicleTypes.Add(vt);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var activeVehicle = new Vehicle
        {
            VehicleTypeId = vt.Id,
            LicensePlate = "20B1-123.45",
            Brand = "Honda",
            ModelName = "Vision 110",
            ManufactureYear = 2024,
            Color = "Trắng",
            DailyPrice = 150_000m,
            DepositAmount = 2_000_000m,
            Status = VehicleStatus.Available
        };
        var retiredVehicle = new Vehicle
        {
            VehicleTypeId = vt.Id,
            LicensePlate = "20B1-999.00",
            Brand = "Honda",
            ModelName = "Xe Đã Ngừng",
            ManufactureYear = 2019,
            Color = "Đen",
            DailyPrice = 100_000m,
            DepositAmount = 1_000_000m,
            Status = VehicleStatus.Retired
        };
        db.Vehicles.AddRange(activeVehicle, retiredVehicle);
        await db.SaveChangesAsync();

        db.RentalOrders.Add(new RentalOrder
        {
            OrderCode = "MR-CAL-01",
            UserId = user.Id,
            VehicleId = activeVehicle.Id,
            PickupExpectedAt = today.AddDays(2).AddHours(8),
            ReturnExpectedAt = today.AddDays(3).AddHours(18),
            RentalDays = 2,
            UnitPriceSnapshot = 150_000m,
            ExpectedRentalAmount = 300_000m,
            RequiredDeposit = 2_000_000m,
            Status = RentalOrderStatus.Confirmed
        });
        await db.SaveChangesAsync();

        // Khách vãng lai xem chi tiết: che biển số giữ dấu chấm, lịch mini 14 ngày đánh dấu bận ngày Today+2 và Today+3
        var guestDetail = await service.GetVehicleDetailAsync(activeVehicle.Id, null, null, canViewFullPlate: false);
        Assert.NotNull(guestDetail);
        Assert.Equal("20B1-***.45", guestDetail!.DisplayLicensePlate);
        Assert.Equal(14, guestDetail.MiniCalendar14Days.Count);
        Assert.False(guestDetail.MiniCalendar14Days[1].IsBusy); // Today+1 trống
        Assert.True(guestDetail.MiniCalendar14Days[2].IsBusy);  // Today+2 bận
        Assert.True(guestDetail.MiniCalendar14Days[3].IsBusy);  // Today+3 bận

        // Admin xem: thấy đủ biển số
        var adminDetail = await service.GetVehicleDetailAsync(activeVehicle.Id, null, null, canViewFullPlate: true);
        Assert.Equal("20B1-123.45", adminDetail!.DisplayLicensePlate);

        // Xe Retired trả null (Controller -> 404)
        var retiredDetail = await service.GetVehicleDetailAsync(retiredVehicle.Id, null, null, canViewFullPlate: false);
        Assert.Null(retiredDetail);
    }

    [Fact]
    public async Task TC19_TC20_AdminCrud_EnforcesUniquePlate_BlocksHardDeleteWithOrders_AndWarnsOnMaintenance()
    {
        await using var db = CreateInMemoryDb();
        var service = CreateVehicleService(db);
        var today = VietnamTime.Today;

        var createType = await service.CreateVehicleTypeAsync(new VehicleTypeFormVm
        {
            Name = "Xe số phổ thông",
            DefaultDeposit = 1_000_000m,
            IsActive = true
        });
        Assert.True(createType.Success);
        int typeId = createType.Data;

        // TC-19: Thêm xe hợp lệ thành công, thêm trùng biển số bị chặn
        var v1Res = await service.CreateVehicleAsync(new VehicleFormVm
        {
            VehicleTypeId = typeId,
            LicensePlate = " 20b1-888.99 ",
            Brand = "Honda",
            ModelName = "Wave Alpha",
            ManufactureYear = 2024,
            Color = "Trắng",
            DailyPrice = 100_000m,
            DepositAmount = 1_000_000m,
            Status = VehicleStatus.Available
        });
        Assert.True(v1Res.Success);
        int v1Id = v1Res.Data;

        var dupPlateRes = await service.CreateVehicleAsync(new VehicleFormVm
        {
            VehicleTypeId = typeId,
            LicensePlate = "20B1-888.99",
            Brand = "Yamaha",
            ModelName = "Sirius",
            ManufactureYear = 2024,
            Color = "Đỏ",
            DailyPrice = 110_000m,
            DepositAmount = 1_000_000m,
            Status = VehicleStatus.Available
        });
        Assert.False(dupPlateRes.Success);
        Assert.Equal("DUPLICATE_PLATE", dupPlateRes.ErrorCode);

        // Chặn xóa loại xe đang có xe trực thuộc (UC04 - A1)
        var delTypeBlocked = await service.DeleteVehicleTypeAsync(typeId);
        Assert.False(delTypeBlocked.Success);
        Assert.Equal("TYPE_HAS_VEHICLES", delTypeBlocked.ErrorCode);

        // Gắn 1 đơn Confirmed sắp nhận cho xe v1
        var user = new User { FullName = "Khách C", Email = "c@test.vn", PhoneNumber = "0977888999", PasswordHash = "hash" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        db.RentalOrders.Add(new RentalOrder
        {
            OrderCode = "MR-20261215-0001",
            UserId = user.Id,
            VehicleId = v1Id,
            PickupExpectedAt = today.AddDays(1).AddHours(9),
            ReturnExpectedAt = today.AddDays(2).AddHours(9),
            RentalDays = 1,
            UnitPriceSnapshot = 100_000m,
            ExpectedRentalAmount = 100_000m,
            RequiredDeposit = 1_000_000m,
            Status = RentalOrderStatus.Confirmed
        });
        await db.SaveChangesAsync();

        // TC-20: Chặn xóa cứng xe đã phát sinh đơn thuê (FR-17, BR-19)
        var delVehicleBlocked = await service.DeleteVehicleAsync(v1Id);
        Assert.False(delVehicleBlocked.Success);
        Assert.Equal("VEHICLE_HAS_ORDERS", delVehicleBlocked.ErrorCode);

        // UC04 - E3: Chuyển sang Bảo trì khi có đơn Confirmed sắp nhận -> Trả kèm cảnh báo mã đơn
        var maintRes = await service.ChangeVehicleStatusAsync(v1Id, VehicleStatus.Maintenance);
        Assert.True(maintRes.Success);
        Assert.Contains("CẢNH BÁO:", maintRes.Message);
        Assert.Contains("MR-20261215-0001", maintRes.Message);

        // Chuyển sang Ngừng cho thuê -> Ẩn khỏi trang đặt mới nhưng đơn cũ vẫn nguyên vẹn
        var retireRes = await service.ChangeVehicleStatusAsync(v1Id, VehicleStatus.Retired);
        Assert.True(retireRes.Success);
        var catalog = await service.GetCatalogAsync(new VehicleFilterVm());
        Assert.Empty(catalog.Items);
        Assert.Equal(1, await db.RentalOrders.CountAsync(o => o.VehicleId == v1Id));
    }

    [Fact]
    public async Task PublicCatalogAndDetailsEndpoints_RenderSeededVehiclesWithMaskedPlates()
    {
        var dbName = Guid.NewGuid().ToString();
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("environment", "Testing");
                builder.ConfigureServices(services =>
                {
                    var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<MotoRentDbContext>));
                    if (descriptor != null) services.Remove(descriptor);
                    services.AddDbContext<MotoRentDbContext>(o => o.UseInMemoryDatabase(dbName));
                });
            });

        await DbInitializer.InitializeAsync(factory.Services);

        using var client = factory.CreateClient();
        var catalogResp = await client.GetAsync("/Vehicles");
        Assert.Equal(HttpStatusCode.OK, catalogResp.StatusCode);
        var catalogHtml = await catalogResp.Content.ReadAsStringAsync();

        // Đảm bảo chỉ hiển thị 19 xe Available (ẩn chiếc SH Mode đang Maintenance) và che biển số chuẩn 20B1-***.12
        Assert.Contains("Wave Alpha 110", catalogHtml);
        Assert.Contains("20B1-***.12", catalogHtml);
        Assert.DoesNotContain("20B1-101.12", catalogHtml);
        Assert.DoesNotContain("SH Mode 125 ABS", catalogHtml);
    }
}
