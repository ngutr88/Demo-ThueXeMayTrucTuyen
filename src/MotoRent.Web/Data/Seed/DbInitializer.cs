using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;

namespace MotoRent.Web.Data.Seed;

/// <summary>
/// Khởi tạo dữ liệu mẫu idempotent (1 Admin, tài khoản khách mẫu, 4 loại xe & đủ 20 chiếc xe thực tế theo PRD Mục 13.1).
/// </summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MotoRentDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        if (db.Database.IsRelational())
        {
            await db.Database.MigrateAsync();
        }
        else
        {
            await db.Database.EnsureCreatedAsync();
        }

        var hasher = new PasswordHasher<User>();
        var now = VietnamTime.Now;

        // 1. Seed Admin & Sample Customers
        if (!await db.Users.AnyAsync(u => u.Email == "admin@motorent.vn"))
        {
            var admin = new User
            {
                FullName = "Quản trị viên MotoRent",
                Email = "admin@motorent.vn",
                PhoneNumber = "0988123456",
                Address = "Số 128 Đường Z115, TP. Thái Nguyên",
                Role = UserRole.Admin,
                IsActive = true,
                CreatedAt = now
            };
            admin.PasswordHash = hasher.HashPassword(admin, "Admin@123");
            db.Users.Add(admin);
        }

        if (!await db.Users.AnyAsync(u => u.Email == "nguyenvana@gmail.com"))
        {
            var customer1 = new User
            {
                FullName = "Nguyễn Văn A",
                Email = "nguyenvana@gmail.com",
                PhoneNumber = "0912345678",
                Address = "P. Quyết Thắng, TP. Thái Nguyên",
                DriverLicenseNo = "200199001234",
                Role = UserRole.Customer,
                IsActive = true,
                CreatedAt = now
            };
            customer1.PasswordHash = hasher.HashPassword(customer1, "Khach@123");

            var customer2 = new User
            {
                FullName = "Trần Thị B",
                Email = "tranthib@gmail.com",
                PhoneNumber = "0987654321",
                Address = "P. Tân Thịnh, TP. Thái Nguyên",
                DriverLicenseNo = "200201005678",
                Role = UserRole.Customer,
                IsActive = true,
                CreatedAt = now
            };
            customer2.PasswordHash = hasher.HashPassword(customer2, "Khach@123");

            db.Users.AddRange(customer1, customer2);
        }

        // 2. Seed 4 loại xe
        if (!await db.VehicleTypes.AnyAsync())
        {
            db.VehicleTypes.AddRange(
                new VehicleType
                {
                    Name = "Xe số phổ thông",
                    DefaultDeposit = 1_000_000m,
                    Description = "Bền bỉ, cực kỳ tiết kiệm xăng, phù hợp sinh viên và đi lại hằng ngày."
                },
                new VehicleType
                {
                    Name = "Xe tay ga đô thị",
                    DefaultDeposit = 2_000_000m,
                    Description = "Vận hành êm ái, cốp rộng tiện lợi cho 2 người di chuyển trong phố."
                },
                new VehicleType
                {
                    Name = "Xe côn tay thể thao",
                    DefaultDeposit = 3_000_000m,
                    Description = "Động cơ mạnh mẽ, bám đường tốt cho cung đường dài và đèo dốc."
                },
                new VehicleType
                {
                    Name = "Xe máy điện thông minh",
                    DefaultDeposit = 1_500_000m,
                    Description = "Thân thiện môi trường, vận hành không tiếng ồn, chi phí sạc thấp."
                }
            );
            await db.SaveChangesAsync();
        }
        else
        {
            await db.SaveChangesAsync();
        }

        // 3. Seed đủ 20 chiếc xe thực tế thuộc 4 loại (theo đặc tả docs/06 Mục 4.2)
        if (!await db.Vehicles.AnyAsync())
        {
            var types = await db.VehicleTypes.ToDictionaryAsync(t => t.Name, t => t.Id);
            int tSo = types["Xe số phổ thông"];
            int tGa = types["Xe tay ga đô thị"];
            int tCon = types["Xe côn tay thể thao"];
            int tDien = types["Xe máy điện thông minh"];

            var vehicles = new List<Vehicle>
            {
                // --- 6 Xe số phổ thông ---
                new() { VehicleTypeId = tSo, LicensePlate = "20B1-101.12", Brand = "Honda", ModelName = "Wave Alpha 110", ManufactureYear = 2024, Color = "Trắng", DailyPrice = 100_000m, DepositAmount = 1_000_000m, ImageUrl = "/uploads/vehicles/underbone.svg", Description = "Tiêu hao ~1.7L/100km, gọn nhẹ dễ điều khiển, trang bị sẵn 02 mũ bảo hiểm đạt chuẩn.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tSo, LicensePlate = "20B1-102.34", Brand = "Honda", ModelName = "Wave Alpha 110", ManufactureYear = 2023, Color = "Xanh đen", DailyPrice = 100_000m, DepositAmount = 1_000_000m, ImageUrl = "/uploads/vehicles/underbone.svg", Description = "Máy êm, bảo dưỡng định kỳ chính hãng, kèm 02 mũ bảo hiểm và áo mưa.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tSo, LicensePlate = "20B1-105.68", Brand = "Honda", ModelName = "Blade 110", ManufactureYear = 2023, Color = "Đen đỏ", DailyPrice = 110_000m, DepositAmount = 1_000_000m, ImageUrl = "/uploads/vehicles/underbone.svg", Description = "Kiểu dáng khỏe khoắn, phanh đĩa trước an toàn, rất tiết kiệm nhiên liệu.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tSo, LicensePlate = "20B2-211.45", Brand = "Yamaha", ModelName = "Sirius FI 115", ManufactureYear = 2024, Color = "Đỏ đen", DailyPrice = 110_000m, DepositAmount = 1_000_000m, ImageUrl = "/uploads/vehicles/underbone.svg", Description = "Phun xăng điện tử FI bốc và tiết kiệm, phù hợp đi học và đi làm quanh thành phố.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tSo, LicensePlate = "20B2-219.80", Brand = "Yamaha", ModelName = "Sirius FI 115", ManufactureYear = 2023, Color = "Xám ánh kim", DailyPrice = 110_000m, DepositAmount = 1_000_000m, ImageUrl = "/uploads/vehicles/underbone.svg", Description = "Xe mới đẹp, lốp mới thay, kèm sẵn giá đỡ điện thoại trên ghi-đông.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tSo, LicensePlate = "20B1-308.99", Brand = "Honda", ModelName = "Future 125 FI", ManufactureYear = 2024, Color = "Xanh nhám", DailyPrice = 130_000m, DepositAmount = 1_500_000m, ImageUrl = "/uploads/vehicles/underbone.svg", Description = "Dòng xe số cao cấp máy 125cc đầm chắc, cốp để vừa mũ bảo hiểm nửa đầu.", Status = VehicleStatus.Available, CreatedAt = now },

                // --- 8 Xe tay ga đô thị (có 1 chiếc SH Mode đặt Maintenance để test bộ lọc) ---
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-123.45", Brand = "Honda", ModelName = "Vision 110 Smartkey", ManufactureYear = 2024, Color = "Trắng ngọc", DailyPrice = 150_000m, DepositAmount = 2_000_000m, ImageUrl = "/uploads/vehicles/scooter.svg", Description = "Khóa thông minh Smartkey, cổng sạc điện thoại cốp trước, kèm 02 mũ bảo hiểm.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-234.56", Brand = "Honda", ModelName = "Vision 110 Cá tính", ManufactureYear = 2024, Color = "Xanh xám", DailyPrice = 150_000m, DepositAmount = 2_000_000m, ImageUrl = "/uploads/vehicles/scooter.svg", Description = "Bánh trước lớn 16 inch tôn dáng, sàn để chân rộng rãi, cực kỳ dễ lái.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-345.67", Brand = "Honda", ModelName = "Vision 110 Thể thao", ManufactureYear = 2023, Color = "Đen nhám", DailyPrice = 140_000m, DepositAmount = 2_000_000m, ImageUrl = "/uploads/vehicles/scooter.svg", Description = "Tiết kiệm xăng eSP+, vận hành mượt mà trong phố đông.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-678.90", Brand = "Honda", ModelName = "Air Blade 125", ManufactureYear = 2024, Color = "Đỏ đen", DailyPrice = 170_000m, DepositAmount = 2_500_000m, ImageUrl = "/uploads/vehicles/scooter.svg", Description = "Động cơ eSP+ 4 van mạnh mẽ, cốp rộng 23.2 lít có đèn soi và cổng sạc USB.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-689.01", Brand = "Honda", ModelName = "Air Blade 160 ABS", ManufactureYear = 2024, Color = "Xanh xám đen", DailyPrice = 190_000m, DepositAmount = 3_000_000m, ImageUrl = "/uploads/vehicles/scooter.svg", Description = "Phanh chống bó cứng ABS an toàn khi trời mưa, máy 160cc vượt dốc khỏe.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-712.33", Brand = "Honda", ModelName = "Lead 125 Cốp rộng", ManufactureYear = 2023, Color = "Bạc mờ", DailyPrice = 160_000m, DepositAmount = 2_000_000m, ImageUrl = "/uploads/vehicles/scooter.svg", Description = "Siêu cốp 37 lít chứa thoải mái 2 mũ bảo hiểm cùng balo du lịch.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B2-805.22", Brand = "Yamaha", ModelName = "Grande Hybrid", ManufactureYear = 2024, Color = "Trắng hồng", DailyPrice = 160_000m, DepositAmount = 2_000_000m, ImageUrl = "/uploads/vehicles/scooter.svg", Description = "Trợ lực điện Hybrid siêu tiết kiệm xăng (~1.66L/100km), trọng lượng nhẹ chỉ 101kg.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-999.88", Brand = "Honda", ModelName = "SH Mode 125 ABS", ManufactureYear = 2024, Color = "Xám xi măng", DailyPrice = 220_000m, DepositAmount = 3_000_000m, ImageUrl = "/uploads/vehicles/scooter.svg", Description = "Xe tay ga thời trang cao cấp, phanh ABS (Hiện đang bảo dưỡng định kỳ tại cửa hàng).", Status = VehicleStatus.Maintenance, CreatedAt = now },

                // --- 3 Xe côn tay thể thao ---
                new() { VehicleTypeId = tCon, LicensePlate = "20B1-515.77", Brand = "Honda", ModelName = "Winner X V3 ABS", ManufactureYear = 2024, Color = "Đỏ đen trắng", DailyPrice = 180_000m, DepositAmount = 3_000_000m, ImageUrl = "/uploads/vehicles/manual-sport.svg", Description = "Hộp số 6 cấp, nồi chống trượt hai chiều, phanh ABS đi Hồ Núi Cốc / Tam Đảo cực đầm.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tCon, LicensePlate = "20B1-526.88", Brand = "Honda", ModelName = "Winner X V3 Thể thao", ManufactureYear = 2023, Color = "Bạc đen", DailyPrice = 180_000m, DepositAmount = 3_000_000m, ImageUrl = "/uploads/vehicles/manual-sport.svg", Description = "Trang bị sẵn baga sau chằng đồ, xích phốt cao su êm ái, kèm 02 mũ 3/4.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tCon, LicensePlate = "20B2-588.99", Brand = "Yamaha", ModelName = "Exciter 155 VVA", ManufactureYear = 2024, Color = "Xanh GP", DailyPrice = 200_000m, DepositAmount = 3_000_000m, ImageUrl = "/uploads/vehicles/manual-sport.svg", Description = "Van biến thiên VVA 155cc mạnh mẽ, khóa Smartkey, đèn LED tăng sáng.", Status = VehicleStatus.Available, CreatedAt = now },

                // --- 3 Xe máy điện thông minh ---
                new() { VehicleTypeId = tDien, LicensePlate = "20MĐ1-018.92", Brand = "VinFast", ModelName = "Evo200", ManufactureYear = 2025, Color = "Trắng ngọc trai", DailyPrice = 130_000m, DepositAmount = 1_500_000m, ImageUrl = "/uploads/vehicles/electric-moto.svg", Description = "Pin LFP quãng đường tới 150km/lần sạc thực tế, kèm bộ sạc chính hãng theo xe.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tDien, LicensePlate = "20MĐ1-024.16", Brand = "VinFast", ModelName = "Evo200 Lite", ManufactureYear = 2025, Color = "Vàng tươi", DailyPrice = 120_000m, DepositAmount = 1_500_000m, ImageUrl = "/uploads/vehicles/electric-moto.svg", Description = "Giới hạn tốc độ an toàn dưới 50km/h, phù hợp học sinh/sinh viên đi nội thành.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tDien, LicensePlate = "20MĐ1-068.55", Brand = "VinFast", ModelName = "Feliz S", ManufactureYear = 2024, Color = "Xanh rêu", DailyPrice = 150_000m, DepositAmount = 2_000_000m, ImageUrl = "/uploads/vehicles/electric-moto.svg", Description = "Gầm cao thoáng, bánh lớn 14 inch, cốp rộng 25 lít kèm sạc zin 1000W.", Status = VehicleStatus.Available, CreatedAt = now }
            };

            db.Vehicles.AddRange(vehicles);
            await db.SaveChangesAsync();
            logger.LogInformation("DbInitializer: Đã khởi tạo thành công 20 mẫu xe thực tế thuộc 4 nhóm dòng xe.");
        }
    }
}
