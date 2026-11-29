using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.ViewModels.Chat;

namespace MotoRent.Web.Data.Seed;

/// <summary>
/// Khởi tạo dữ liệu mẫu idempotent theo mốc ngày tương đối VietnamTime.Today:
/// 1 Admin + 30 Khách hàng, 4 loại xe, 20 chiếc xe, 20 cặp PolicyFaq (5 nhóm) và 60 đơn thuê đa trạng thái.
/// </summary>
public static class DbInitializer
{
    private static readonly string[] ExtraCustomerNames =
    [
        "Lê Hoàng Nam", "Phạm Minh Tuấn", "Hoàng Thu Trang", "Vũ Đức Anh",
        "Đặng Ngọc Linh", "Bùi Quang Huy", "Đỗ Thị Mai", "Ngô Gia Bảo",
        "Dương Thanh Tùng", "Lý Khánh Vy", "Trương Văn Kiên", "Phan Thị Hương",
        "Đinh Quốc Việt", "Hà Minh Châu", "Lương Tuấn Kiệt", "Tạ Thị Ngọc",
        "Chu Văn Dũng", "Mai Phương Thảo", "Trịnh Đình Phong", "Đoàn Thị Yến",
        "Cao Xuân Trường", "Nông Thị Lan", "Quách Minh Khôi", "Lại Thu Hà",
        "Kiều Văn Thắng", "tô Ngọc Ánh", "Mạc Quốc Khánh", "Vi Thị Hồng"
    ];

    private static readonly string[] SampleWards =
    [
        "P. Quang Trung, TP. Thái Nguyên",
        "P. Hoàng Văn Thụ, TP. Thái Nguyên",
        "P. Phan Đình Phùng, TP. Thái Nguyên",
        "P. Gia Sàng, TP. Thái Nguyên",
        "P. Đồng Quang, TP. Thái Nguyên",
        "P. Thịnh Đán, TP. Thái Nguyên",
        "P. Tân Lập, TP. Thái Nguyên"
    ];

    private static readonly string[] SampleAvailableLicensePlates =
    [
        "20B1-101.12", "20B1-102.34", "20B1-105.68", "20B2-211.45", "20B2-219.80", "20B1-308.99",
        "20B1-123.45", "20B1-234.56", "20B1-345.67", "20B1-678.90", "20B1-689.01", "20B1-712.33", "20B2-805.22",
        "20B1-515.77", "20B1-526.88", "20B2-588.99", "20MĐ1-018.92", "20MĐ1-024.16", "20MĐ1-068.55"
    ];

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
        var today = now.Date;

        // 1. Seed 1 Admin + 30 Khách hàng mẫu (Idempotent)
        var existingEmails = (await db.Users.AsNoTracking().Select(u => u.Email).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool usersAdded = false;

        if (!existingEmails.Contains("admin@motorent.vn"))
        {
            var admin = new User
            {
                FullName = "Quản trị viên MotoRent",
                Email = "admin@motorent.vn",
                PhoneNumber = "0988123456",
                Address = "Số 128 Đường Z115, TP. Thái Nguyên",
                Role = UserRole.Admin,
                IsActive = true,
                CreatedAt = today.AddDays(-60).AddHours(8)
            };
            admin.PasswordHash = hasher.HashPassword(admin, "Admin@123");
            db.Users.Add(admin);
            usersAdded = true;
        }

        if (!existingEmails.Contains("nguyenvana@gmail.com"))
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
                CreatedAt = today.AddDays(-55).AddHours(9)
            };
            customer1.PasswordHash = hasher.HashPassword(customer1, "Khach@123");
            db.Users.Add(customer1);
            usersAdded = true;
        }

        if (!existingEmails.Contains("tranthib@gmail.com"))
        {
            var customer2 = new User
            {
                FullName = "Trần Thị B",
                Email = "tranthib@gmail.com",
                PhoneNumber = "0987654321",
                Address = "P. Tân Thịnh, TP. Thái Nguyên",
                DriverLicenseNo = "200201005678",
                Role = UserRole.Customer,
                IsActive = true,
                CreatedAt = today.AddDays(-54).AddHours(10)
            };
            customer2.PasswordHash = hasher.HashPassword(customer2, "Khach@123");
            db.Users.Add(customer2);
            usersAdded = true;
        }

        // Băm mật khẩu "Khach@123" 1 lần duy nhất cho 28 khách hàng phụ (khach03..khach30)
        string? sharedCustomerHash = null;
        for (int idx = 3; idx <= 30; idx++)
        {
            string email = $"khach{idx:00}@motorent.vn";
            if (existingEmails.Contains(email))
            {
                continue;
            }

            sharedCustomerHash ??= hasher.HashPassword(new User(), "Khach@123");
            string rawName = ExtraCustomerNames[idx - 3];
            string fullName = char.ToUpperInvariant(rawName[0]) + rawName[1..];

            db.Users.Add(new User
            {
                FullName = fullName,
                Email = email,
                PhoneNumber = $"09130000{idx:00}",
                Address = SampleWards[(idx - 3) % SampleWards.Length],
                DriverLicenseNo = $"20020200{idx:0000}",
                PasswordHash = sharedCustomerHash,
                Role = UserRole.Customer,
                IsActive = true,
                CreatedAt = today.AddDays(-53 + (idx % 20)).AddHours(8 + (idx % 8))
            });
            usersAdded = true;
        }

        if (usersAdded)
        {
            await db.SaveChangesAsync();
            logger.LogInformation("DbInitializer: Đã đảm bảo đủ tài khoản Quản trị viên và 30 Khách hàng mẫu.");
        }

        // 2. Seed 4 loại xe
        {
            var existingTypeNames = (await db.VehicleTypes.Select(t => t.Name).ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var sampleTypes = new[]
            {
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
            };
            var missingTypes = sampleTypes.Where(t => !existingTypeNames.Contains(t.Name)).ToList();
            if (missingTypes.Count > 0)
            {
                db.VehicleTypes.AddRange(missingTypes);
                await db.SaveChangesAsync();
            }
        }

        // 3. Seed đủ 20 chiếc xe thực tế thuộc 4 loại (19 Available + 1 Maintenance)
        if (!await db.Vehicles.AnyAsync())
        {
            var types = (await db.VehicleTypes.ToListAsync())
                .ToDictionary(t => t.Name, t => t.Id, StringComparer.OrdinalIgnoreCase);
            int tSo = types["Xe số phổ thông"];
            int tGa = types["Xe tay ga đô thị"];
            int tCon = types["Xe côn tay thể thao"];
            int tDien = types["Xe máy điện thông minh"];

            var vehicles = new List<Vehicle>
            {
                // --- 6 Xe số phổ thông ---
                new() { VehicleTypeId = tSo, LicensePlate = "20B1-101.12", Brand = "Honda", ModelName = "Wave Alpha 110", ManufactureYear = 2024, Color = "Trắng", DailyPrice = 100_000m, DepositAmount = 1_000_000m, ImageUrl = "/images/vehicles/wave-alpha-110-trang.png", Description = "Tiêu hao ~1.7L/100km, gọn nhẹ dễ điều khiển, trang bị sẵn 02 mũ bảo hiểm đạt chuẩn.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tSo, LicensePlate = "20B1-102.34", Brand = "Honda", ModelName = "Wave Alpha 110", ManufactureYear = 2023, Color = "Xanh đen", DailyPrice = 100_000m, DepositAmount = 1_000_000m, ImageUrl = "/images/vehicles/wave-alpha-110-xanh-den.png", Description = "Máy êm, bảo dưỡng định kỳ chính hãng, kèm 02 mũ bảo hiểm và áo mưa.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tSo, LicensePlate = "20B1-105.68", Brand = "Honda", ModelName = "Blade 110", ManufactureYear = 2023, Color = "Đen đỏ", DailyPrice = 110_000m, DepositAmount = 1_000_000m, ImageUrl = "/images/vehicles/blade-110-den-do.png", Description = "Kiểu dáng khỏe khoắn, phanh đĩa trước an toàn, rất tiết kiệm nhiên liệu.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tSo, LicensePlate = "20B2-211.45", Brand = "Yamaha", ModelName = "Sirius FI 115", ManufactureYear = 2024, Color = "Đỏ đen", DailyPrice = 110_000m, DepositAmount = 1_000_000m, ImageUrl = "/images/vehicles/sirius-fi-115-do-den.png", Description = "Phun xăng điện tử FI bốc và tiết kiệm, phù hợp đi học và đi làm quanh thành phố.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tSo, LicensePlate = "20B2-219.80", Brand = "Yamaha", ModelName = "Sirius FI 115", ManufactureYear = 2023, Color = "Xám ánh kim", DailyPrice = 110_000m, DepositAmount = 1_000_000m, ImageUrl = "/images/vehicles/sirius-fi-115-xam-anh-kim.png", Description = "Xe mới đẹp, lốp mới thay, kèm sẵn giá đỡ điện thoại trên ghi-đông.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tSo, LicensePlate = "20B1-308.99", Brand = "Honda", ModelName = "Future 125 FI", ManufactureYear = 2024, Color = "Xanh nhám", DailyPrice = 130_000m, DepositAmount = 1_500_000m, ImageUrl = "/images/vehicles/future-125-fi-xanh-nham.png", Description = "Dòng xe số cao cấp máy 125cc đầm chắc, cốp để vừa mũ bảo hiểm nửa đầu.", Status = VehicleStatus.Available, CreatedAt = now },

                // --- 8 Xe tay ga đô thị (có 1 chiếc SH Mode đặt Maintenance để test bộ lọc) ---
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-123.45", Brand = "Honda", ModelName = "Vision 110 Smartkey", ManufactureYear = 2024, Color = "Trắng ngọc", DailyPrice = 150_000m, DepositAmount = 2_000_000m, ImageUrl = "/images/vehicles/vision-110-trang-ngoc.png", Description = "Khóa thông minh Smartkey, cổng sạc điện thoại cốp trước, kèm 02 mũ bảo hiểm.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-234.56", Brand = "Honda", ModelName = "Vision 110 Cá tính", ManufactureYear = 2024, Color = "Xanh xám", DailyPrice = 150_000m, DepositAmount = 2_000_000m, ImageUrl = "/images/vehicles/vision-110-xanh-xam.png", Description = "Bánh trước lớn 16 inch tôn dáng, sàn để chân rộng rãi, cực kỳ dễ lái.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-345.67", Brand = "Honda", ModelName = "Vision 110 Thể thao", ManufactureYear = 2023, Color = "Đen nhám", DailyPrice = 140_000m, DepositAmount = 2_000_000m, ImageUrl = "/images/vehicles/vision-110-den-nham.png", Description = "Tiết kiệm xăng eSP+, vận hành mượt mà trong phố đông.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-678.90", Brand = "Honda", ModelName = "Air Blade 125", ManufactureYear = 2024, Color = "Đỏ đen", DailyPrice = 170_000m, DepositAmount = 2_500_000m, ImageUrl = "/images/vehicles/air-blade-125-do-den.png", Description = "Động cơ eSP+ 4 van mạnh mẽ, cốp rộng 23.2 lít có đèn soi và cổng sạc USB.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-689.01", Brand = "Honda", ModelName = "Air Blade 160 ABS", ManufactureYear = 2024, Color = "Xanh xám đen", DailyPrice = 190_000m, DepositAmount = 3_000_000m, ImageUrl = "/images/vehicles/air-blade-160-xanh-xam-den.png", Description = "Phanh chống bó cứng ABS an toàn khi trời mưa, máy 160cc vượt dốc khỏe.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-712.33", Brand = "Honda", ModelName = "Lead 125 Cốp rộng", ManufactureYear = 2023, Color = "Bạc mờ", DailyPrice = 160_000m, DepositAmount = 2_000_000m, ImageUrl = "/images/vehicles/lead-125-bac-mo.png", Description = "Siêu cốp 37 lít chứa thoải mái 2 mũ bảo hiểm cùng balo du lịch.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B2-805.22", Brand = "Yamaha", ModelName = "Grande Hybrid", ManufactureYear = 2024, Color = "Trắng hồng", DailyPrice = 160_000m, DepositAmount = 2_000_000m, ImageUrl = "/images/vehicles/grande-hybrid-trang-hong.png", Description = "Trợ lực điện Hybrid siêu tiết kiệm xăng (~1.66L/100km), trọng lượng nhẹ chỉ 101kg.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tGa, LicensePlate = "20B1-999.88", Brand = "Honda", ModelName = "SH Mode 125 ABS", ManufactureYear = 2024, Color = "Xám xi măng", DailyPrice = 220_000m, DepositAmount = 3_000_000m, ImageUrl = "/images/vehicles/sh-mode-125-xam-xi-mang.png", Description = "Xe tay ga thời trang cao cấp, phanh ABS (Hiện đang bảo dưỡng định kỳ tại cửa hàng).", Status = VehicleStatus.Maintenance, CreatedAt = now },

                // --- 3 Xe côn tay thể thao ---
                new() { VehicleTypeId = tCon, LicensePlate = "20B1-515.77", Brand = "Honda", ModelName = "Winner X V3 ABS", ManufactureYear = 2024, Color = "Đỏ đen trắng", DailyPrice = 180_000m, DepositAmount = 3_000_000m, ImageUrl = "/images/vehicles/winner-x-v3-do-den-trang.png", Description = "Hộp số 6 cấp, nồi chống trượt hai chiều, phanh ABS đi Hồ Núi Cốc / Tam Đảo cực đầm.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tCon, LicensePlate = "20B1-526.88", Brand = "Honda", ModelName = "Winner X V3 Thể thao", ManufactureYear = 2023, Color = "Bạc đen", DailyPrice = 180_000m, DepositAmount = 3_000_000m, ImageUrl = "/images/vehicles/winner-x-v3-bac-den.png", Description = "Trang bị sẵn baga sau chằng đồ, xích phốt cao su êm ái, kèm 02 mũ 3/4.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tCon, LicensePlate = "20B2-588.99", Brand = "Yamaha", ModelName = "Exciter 155 VVA", ManufactureYear = 2024, Color = "Xanh GP", DailyPrice = 200_000m, DepositAmount = 3_000_000m, ImageUrl = "/images/vehicles/exciter-155-vva-xanh-gp.png", Description = "Van biến thiên VVA 155cc mạnh mẽ, khóa Smartkey, đèn LED tăng sáng.", Status = VehicleStatus.Available, CreatedAt = now },

                // --- 3 Xe máy điện thông minh ---
                new() { VehicleTypeId = tDien, LicensePlate = "20MĐ1-018.92", Brand = "VinFast", ModelName = "Evo200", ManufactureYear = 2025, Color = "Trắng ngọc trai", DailyPrice = 130_000m, DepositAmount = 1_500_000m, ImageUrl = "/images/vehicles/evo200-trang-ngoc-trai.png", Description = "Pin LFP quãng đường tới 150km/lần sạc thực tế, kèm bộ sạc chính hãng theo xe.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tDien, LicensePlate = "20MĐ1-024.16", Brand = "VinFast", ModelName = "Evo200 Lite", ManufactureYear = 2025, Color = "Vàng tươi", DailyPrice = 120_000m, DepositAmount = 1_500_000m, ImageUrl = "/images/vehicles/evo200-lite-vang-tuoi.png", Description = "Giới hạn tốc độ an toàn dưới 50km/h, phù hợp học sinh/sinh viên đi nội thành.", Status = VehicleStatus.Available, CreatedAt = now },
                new() { VehicleTypeId = tDien, LicensePlate = "20MĐ1-068.55", Brand = "VinFast", ModelName = "Feliz S", ManufactureYear = 2024, Color = "Xanh rêu", DailyPrice = 150_000m, DepositAmount = 2_000_000m, ImageUrl = "/images/vehicles/feliz-s-xanh-reu.png", Description = "Gầm cao thoáng, bánh lớn 14 inch, cốp rộng 25 lít kèm sạc zin 1000W.", Status = VehicleStatus.Available, CreatedAt = now }
            };

            db.Vehicles.AddRange(vehicles);
            await db.SaveChangesAsync();
            logger.LogInformation("DbInitializer: Đã khởi tạo thành công 20 mẫu xe thực tế thuộc 4 nhóm dòng xe.");
        }
        else
        {
            // Đồng bộ idempotent đường dẫn ảnh thực tế cho các xe đang dùng SVG/ảnh cũ mặc định (không ghi đè ảnh Admin đã tự tải lên)
            var existingVehicles = await db.Vehicles.ToListAsync();
            int upgradedImages = 0;
            foreach (var v in existingVehicles)
            {
                if (!VehicleImageCatalog.IsLegacyPlaceholderUrl(v.ImageUrl))
                {
                    continue;
                }

                var resolvedPhoto = VehicleImageCatalog.FindModelPhotoUrl(v.Brand, v.ModelName, v.Color);
                if (resolvedPhoto is not null && !string.Equals(v.ImageUrl, resolvedPhoto, StringComparison.Ordinal))
                {
                    v.ImageUrl = resolvedPhoto;
                    upgradedImages++;
                }
            }

            if (upgradedImages > 0)
            {
                await db.SaveChangesAsync();
                logger.LogInformation("DbInitializer: Đã cập nhật ảnh studio chuẩn hóa cho {Count} xe hiện có.", upgradedImages);
            }
        }

        // 4. Seed 20 cặp PolicyFaq chia đều 5 nhóm chuẩn (4 câu/nhóm), khớp thống nhất 100% với CHAT-01..CHAT-10
        if (!await db.PolicyFaqs.AnyAsync())
        {
            var faqs = BuildSeedPolicyFaqs(now);
            db.PolicyFaqs.AddRange(faqs);
            await db.SaveChangesAsync();
            logger.LogInformation("DbInitializer: Đã khởi tạo 20 mục Hỏi đáp Chính sách (PolicyFaqs) thuộc 5 nhóm.");
        }

        // Update the old demo hotline in existing FAQ data as well as fresh seeds.
        var legacyContactFaqs = await db.PolicyFaqs
            .Where(f => f.Answer.Contains("0988.123.456") || (f.Keywords != null && f.Keywords.Contains("0988.123.456")))
            .ToListAsync();
        foreach (var faq in legacyContactFaqs)
        {
            faq.Answer = faq.Answer.Replace("0988.123.456", "0325463641");
            faq.Keywords = faq.Keywords?.Replace("0988.123.456", "0325463641");
            faq.UpdatedAt = now;
        }
        if (legacyContactFaqs.Count > 0)
            await db.SaveChangesAsync();

        // 5. Seed 60 đơn thuê đa trạng thái (28 Completed + 5 InProgress + 8 Confirmed + 10 Pending + 9 Cancelled/Rejected)
        if (!await db.RentalOrders.AnyAsync())
        {
            await SeedSampleOrdersAsync(db, today, now, logger);
        }
    }

    private static List<PolicyFaq> BuildSeedPolicyFaqs(DateTime now) =>
    [
        // --- Nhóm 1: ThuTucGiayTo (4 mục) ---
        new()
        {
            Category = PolicyFaqCategories.ThuTucGiayTo,
            DisplayOrder = 1,
            IsActive = true,
            UpdatedAt = now,
            Question = "Thuê xe máy tại MotoRent cần chuẩn bị những giấy tờ gì?",
            Answer = "Khách hàng cần xuất trình bản gốc Căn cước công dân (CCCD) gắn chip hoặc Hộ chiếu bản gốc còn hạn, kèm theo Giấy phép lái xe (GPLX) hợp lệ phù hợp với phân khối xe khi làm thủ tục nhận xe tại quầy.",
            Keywords = "giấy tờ, cccd, căn cước, hộ chiếu, bằng lái, gplx, thủ tục thuê xe"
        },
        new()
        {
            Category = PolicyFaqCategories.ThuTucGiayTo,
            DisplayOrder = 2,
            IsActive = true,
            UpdatedAt = now,
            Question = "Sinh viên chưa có bằng lái A1 có thuê được xe máy điện không?",
            Answer = "Có. Mẫu xe máy điện VinFast Evo200 Lite giới hạn tốc độ an toàn dưới 50km/h không bắt buộc bằng lái A1, rất phù hợp cho học sinh, sinh viên đủ độ tuổi theo quy định; bạn chỉ cần mang bản gốc CCCD gắn chip và tiền cọc tại quầy.",
            Keywords = "sinh viên, học sinh, chưa có bằng lái, xe máy điện, evo200 lite, dưới 50km/h"
        },
        new()
        {
            Category = PolicyFaqCategories.ThuTucGiayTo,
            DisplayOrder = 3,
            IsActive = true,
            UpdatedAt = now,
            Question = "Cửa hàng có giữ lại giấy tờ gốc hay chấp nhận ảnh chụp CCCD không?",
            Answer = "Cửa hàng bắt buộc đối chiếu bản gốc CCCD gắn chip (hoặc Hộ chiếu gốc) và GPLX trực tiếp tại quầy khi lập biên bản bàn giao xe, không nhận ảnh chụp màn hình. Khách hàng luôn được giữ lại GPLX để lưu thông hợp lệ trên đường.",
            Keywords = "giữ giấy tờ, ảnh chụp cccd, vneid, bản gốc, đối chiếu giấy tờ"
        },
        new()
        {
            Category = PolicyFaqCategories.ThuTucGiayTo,
            DisplayOrder = 4,
            IsActive = true,
            UpdatedAt = now,
            Question = "Cửa hàng có hỗ trợ giao xe tận nơi ngoài cửa hàng không?",
            Answer = "Hiện tại MotoRent chỉ thực hiện bàn giao xe, đối chiếu giấy tờ và nhận trả xe trực tiếp tại quầy duy nhất: Số 128 Đường Z115, P. Tân Thịnh, TP. Thái Nguyên (chưa hỗ trợ giao nhận xe tận nơi ngoài cửa hàng).",
            Keywords = "giao xe tận nơi, địa chỉ cửa hàng, nhận xe ở đâu, bến xe, khách sạn"
        },

        // --- Nhóm 2: TienCoc (4 mục) ---
        new()
        {
            Category = PolicyFaqCategories.TienCoc,
            DisplayOrder = 1,
            IsActive = true,
            UpdatedAt = now,
            Question = "Mức tiền đặt cọc thuê xe là bao nhiêu và khi nào được hoàn lại?",
            Answer = "Mức tiền đặt cọc từ 1.000.000đ – 3.000.000đ tùy dòng xe (xe số 1.000.000đ – 1.500.000đ, xe máy điện 1.500.000đ – 2.000.000đ, xe tay ga 2.000.000đ – 3.000.000đ, xe côn tay 3.000.000đ). Tiền cọc nộp tại quầy khi nhận xe và được hoàn trả ngay khi trả xe.",
            Keywords = "tiền cọc, đặt cọc bao nhiêu, mức cọc, hoàn cọc, trả cọc"
        },
        new()
        {
            Category = PolicyFaqCategories.TienCoc,
            DisplayOrder = 2,
            IsActive = true,
            UpdatedAt = now,
            Question = "Đặt xe trên website có cần chuyển khoản đặt cọc online trước không?",
            Answer = "Tuyệt đối không. MotoRent không thu tiền thuê hay tiền đặt cọc trực tuyến trên website dưới bất kỳ hình thức nào. Khách hàng đặt giữ lịch miễn phí trên web và chỉ thanh toán, nộp cọc trực tiếp tại quầy khi nhận xe.",
            Keywords = "cọc online, chuyển khoản trước, thanh toán online, đặt xe miễn phí"
        },
        new()
        {
            Category = PolicyFaqCategories.TienCoc,
            DisplayOrder = 3,
            IsActive = true,
            UpdatedAt = now,
            Question = "Khi trả xe có được cấn trừ tiền thuê vào tiền đặt cọc không?",
            Answer = "Có. Khi nhận trả xe tại quầy, khách hàng có thể chọn thanh toán tiền thuê riêng bằng tiền mặt/chuyển khoản để nhận lại nguyên vẹn 100% tiền cọc, hoặc chọn chế độ cấn trừ trực tiếp tiền thuê và phụ phí (nếu có) vào tiền cọc rồi nhận lại phần cọc dư ngay tại quầy.",
            Keywords = "cấn trừ tiền cọc, quyết toán, thanh toán tiền mặt, chuyển khoản tại quầy"
        },
        new()
        {
            Category = PolicyFaqCategories.TienCoc,
            DisplayOrder = 4,
            IsActive = true,
            UpdatedAt = now,
            Question = "Tiền đặt cọc của khách có bị tính lẫn vào doanh thu cửa hàng không?",
            Answer = "Không. Toàn bộ khoản đặt cọc được hệ thống hạch toán độc lập dưới dạng tiền cọc giữ hộ khách hàng, có biên nhận rõ ràng trên chi tiết đơn thuê và được đối soát hoàn trả đầy đủ khi kết thúc hợp đồng thuê.",
            Keywords = "tiền cọc giữ hộ, biên nhận cọc, minh bạch tài chính"
        },

        // --- Nhóm 3: TinhGiaVaGio (4 mục) ---
        new()
        {
            Category = PolicyFaqCategories.TinhGiaVaGio,
            DisplayOrder = 1,
            IsActive = true,
            UpdatedAt = now,
            Question = "Cách tính ngày thuê xe theo chu kỳ 24 giờ được quy định thế nào?",
            Answer = "Mỗi ngày thuê xe được tính tròn theo chu kỳ 24 giờ (1.440 phút) kể từ giờ nhận xe dự kiến. Thời gian thuê tối thiểu tính 1 ngày; phần thời gian lẻ vượt quá bội số 24 giờ sẽ được làm tròn lên thành 1 ngày thuê tiếp theo.",
            Keywords = "tính ngày thuê, chu kỳ 24 giờ, 24h, 1440 phút, làm tròn ngày, cách tính giá"
        },
        new()
        {
            Category = PolicyFaqCategories.TinhGiaVaGio,
            DisplayOrder = 2,
            IsActive = true,
            UpdatedAt = now,
            Question = "Khung giờ mở cửa giao và nhận trả xe hằng ngày là mấy giờ?",
            Answer = "Cửa hàng mở cửa phục vụ giao xe và nhận trả xe từ 07:00 – 21:00 tất cả các ngày trong tuần. Quý khách vui lòng chọn thời điểm nhận và trả xe nằm trong khung giờ 07:00 – 21:00.",
            Keywords = "giờ mở cửa, giờ đóng cửa, khung giờ giao nhận, mấy giờ, 07:00, 21:00"
        },
        new()
        {
            Category = PolicyFaqCategories.TinhGiaVaGio,
            DisplayOrder = 3,
            IsActive = true,
            UpdatedAt = now,
            Question = "Cần đặt xe trước giờ nhận tối thiểu bao lâu?",
            Answer = "Để cửa hàng kịp kiểm tra kỹ thuật xe và chuẩn bị mũ bảo hiểm sạch sẽ, thời điểm nhận xe dự kiến cần cách thời điểm đặt đơn hiện tại tối thiểu 30 phút và thời lượng thuê tối thiểu là 60 phút.",
            Keywords = "đặt trước bao lâu, 30 phút, thời lượng thuê tối thiểu, 60 phút"
        },
        new()
        {
            Category = PolicyFaqCategories.TinhGiaVaGio,
            DisplayOrder = 4,
            IsActive = true,
            UpdatedAt = now,
            Question = "Nếu cửa hàng điều chỉnh bảng giá xe thì đơn đã đặt trước đó có bị tăng giá không?",
            Answer = "Không. Hệ thống tự động lưu cứng đơn giá ngày tại đúng thời điểm quý khách tạo đơn đặt xe thành công, đảm bảo chi phí đơn thuê đã đặt không bị ảnh hưởng bởi các đợt thay đổi giá về sau.",
            Keywords = "đổi giá, tăng giá, giữ nguyên đơn giá, snapshot giá thuê"
        },

        // --- Nhóm 4: HuyDonVaQuaHan (4 mục) ---
        new()
        {
            Category = PolicyFaqCategories.HuyDonVaQuaHan,
            DisplayOrder = 1,
            IsActive = true,
            UpdatedAt = now,
            Question = "Chính sách hủy đơn đặt xe trước khi nhận xe có mất phí không?",
            Answer = "Hoàn toàn miễn phí 0đ trước khi nhận xe. Với đơn đang Chờ xác nhận, bạn tự bấm hủy ngay lập tức trên web tại mục Đơn của tôi. Với đơn Đã xác nhận, bạn gửi yêu cầu hủy trên web để cửa hàng duyệt mở lịch; lưu ý hạn chế hủy sát giờ dưới 24h trước giờ nhận để tránh bị ghi nhận cảnh báo vào hồ sơ.",
            Keywords = "hủy đơn, phí hủy, tự hủy, yêu cầu hủy, dưới 24h, miễn phí 0đ"
        },
        new()
        {
            Category = PolicyFaqCategories.HuyDonVaQuaHan,
            DisplayOrder = 2,
            IsActive = true,
            UpdatedAt = now,
            Question = "Trả xe trễ giờ hẹn được ân hạn bao lâu và tính phí quá hạn thế nào?",
            Answer = "Cửa hàng hỗ trợ ân hạn trả xe trễ miễn phí tối đa 30 phút so với giờ hẹn trả. Nếu trả trễ vượt quá 30 phút, hệ thống tự động tính phí trả trễ theo chu kỳ 24 giờ dựa trên đơn giá ngày của đơn thuê.",
            Keywords = "trả trễ, quá hạn, ân hạn 30 phút, phí trả muộn, phạt quá giờ"
        },
        new()
        {
            Category = PolicyFaqCategories.HuyDonVaQuaHan,
            DisplayOrder = 3,
            IsActive = true,
            UpdatedAt = now,
            Question = "Cửa hàng giữ lịch xe đã xác nhận tối đa bao lâu nếu khách đến trễ (No-show)?",
            Answer = "Đối với đơn Đã xác nhận, cửa hàng giữ xe tối đa 2 giờ sau giờ hẹn nhận. Nếu quá 2 giờ mà khách không đến nhận xe và không liên hệ báo trước qua hotline 0325463641, đơn sẽ bị hủy diện không đến nhận xe (No-show) để giải phóng lịch cho khách khác.",
            Keywords = "giữ xe bao lâu, đến muộn, không đến nhận, no-show, quá 2 giờ"
        },
        new()
        {
            Category = PolicyFaqCategories.HuyDonVaQuaHan,
            DisplayOrder = 4,
            IsActive = true,
            UpdatedAt = now,
            Question = "Đang thuê xe muốn gia hạn thêm ngày hoặc trả xe sớm hơn dự kiến thì làm thế nào?",
            Answer = "Trường hợp muốn gia hạn thêm thời gian thuê hoặc trả xe sớm hơn lịch hẹn, quý khách vui lòng liên hệ trực tiếp hotline 0325463641 trước giờ hẹn trả để nhân viên kiểm tra lịch trống tiếp theo của xe và hỗ trợ thỏa thuận tại quầy.",
            Keywords = "gia hạn thuê, thuê thêm ngày, trả xe sớm, đổi lịch trả, 0325463641"
        },

        // --- Nhóm 5: SuCoVaPhuKien (4 mục) ---
        new()
        {
            Category = PolicyFaqCategories.SuCoVaPhuKien,
            DisplayOrder = 1,
            IsActive = true,
            UpdatedAt = now,
            Question = "Thuê xe máy tại cửa hàng có kèm sẵn mũ bảo hiểm và áo mưa không?",
            Answer = "Có. Mọi chiếc xe khi bàn giao tại quầy đều được trang bị miễn phí 02 mũ bảo hiểm đạt chuẩn đã khử khuẩn sạch sẽ và áo mưa tiện lợi trong cốp xe; riêng dòng xe máy điện luôn kèm theo bộ sạc chính hãng.",
            Keywords = "mũ bảo hiểm, áo mưa, phụ kiện kèm theo, bộ sạc xe điện"
        },
        new()
        {
            Category = PolicyFaqCategories.SuCoVaPhuKien,
            DisplayOrder = 2,
            IsActive = true,
            UpdatedAt = now,
            Question = "Quy định về xăng xe và mức pin khi nhận, trả xe như thế nào?",
            Answer = "Nhân viên ghi rõ mức nhiên liệu hoặc phần trăm pin thực tế vào Biên bản giao xe lúc nhận. Trong suốt hành trình khách hàng tự túc xăng/điện và khi trả xe vui lòng hoàn lại mức xăng tương đương lúc bàn giao.",
            Keywords = "xăng xe, đổ xăng, nhiên liệu, mức pin, sạc pin"
        },
        new()
        {
            Category = PolicyFaqCategories.SuCoVaPhuKien,
            DisplayOrder = 3,
            IsActive = true,
            UpdatedAt = now,
            Question = "Nếu xe gặp sự cố kỹ thuật trên đường thì liên hệ ai để được hỗ trợ?",
            Answer = "Khi xe gặp sự cố kỹ thuật hoặc thủng săm dọc đường, quý khách vui lòng gọi ngay hotline 0325463641 để đội kỹ thuật cửa hàng hướng dẫn xử lý hoặc hỗ trợ đổi xe tương đương nếu lỗi kỹ thuật phát sinh từ phía xe.",
            Keywords = "sự cố, hỏng xe, thủng săm, chết máy, cứu hộ, 0325463641"
        },
        new()
        {
            Category = PolicyFaqCategories.SuCoVaPhuKien,
            DisplayOrder = 4,
            IsActive = true,
            UpdatedAt = now,
            Question = "Nếu không may làm hư hỏng bộ phận xe hoặc mất mũ bảo hiểm thì xử lý thế nào?",
            Answer = "Khi nhận trả xe, cửa hàng đối chiếu thực tế cùng khách hàng dựa trên Biên bản giao xe ban đầu. Nếu có hư hỏng như vỡ gương, trầy xước nặng hoặc mất phụ kiện, mức phí khắc phục được tính minh bạch theo giá linh kiện hãng và có thể cấn trừ trực tiếp vào tiền cọc.",
            Keywords = "hư hỏng, vỡ gương, trầy xước, mất mũ bảo hiểm, đền bù, phụ phí"
        }
    ];

    private static async Task SeedSampleOrdersAsync(
        MotoRentDbContext db,
        DateTime today,
        DateTime now,
        ILogger logger)
    {
        var usersByEmail = (await db.Users.ToListAsync())
            .ToDictionary(u => u.Email, StringComparer.OrdinalIgnoreCase);
        var customerEmails = new[] { "nguyenvana@gmail.com", "tranthib@gmail.com" }
            .Concat(Enumerable.Range(3, 28).Select(i => $"khach{i:00}@motorent.vn"))
            .ToArray();
        var vehiclesByPlate = (await db.Vehicles.Where(v => v.Status == VehicleStatus.Available).ToListAsync())
            .ToDictionary(v => v.LicensePlate, StringComparer.OrdinalIgnoreCase);

        // Không gắn giao dịch demo vào khách/xe thật hoặc giả định danh mục hiện có luôn đủ 19 xe.
        if (!usersByEmail.TryGetValue("admin@motorent.vn", out var admin) || admin.Role != UserRole.Admin
            || customerEmails.Any(email => !usersByEmail.TryGetValue(email, out var user) || user.Role != UserRole.Customer)
            || SampleAvailableLicensePlates.Any(plate => !vehiclesByPlate.ContainsKey(plate)))
        {
            logger.LogInformation("DbInitializer: Bỏ qua đơn mẫu vì bộ tài khoản hoặc danh mục xe mẫu chưa đầy đủ.");
            return;
        }

        var customers = customerEmails.Select(email => usersByEmail[email]).ToList();
        var customerA = customers[0];
        var customerB = customers[1];
        var availVehicles = SampleAvailableLicensePlates.Select(plate => vehiclesByPlate[plate]).ToList();

        var orders = new List<RentalOrder>(60);
        int codeSeq = 1001;

        string NextOrderCode(DateTime createdDate) => $"MR-{createdDate:yyyyMMdd}-{codeSeq++:0000}";

        // =========================================================================
        // A. 28 ĐƠN COMPLETED (Quá khứ today-48 .. today-3 trên availVehicles[0..13], mỗi xe 2 chuyến tách rời)
        // Đủ Handover(Pickup + Return), StatusHistory, Payments (cả tiền mặt/CK và DepositOffset, DepositHeld == 0)
        // =========================================================================
        for (int vIdx = 0; vIdx < 14; vIdx++)
        {
            var vehicle = availVehicles[vIdx];

            for (int trip = 0; trip < 2; trip++)
            {
                int completedIndex = (vIdx * 2) + trip; // 0..27
                var customer = customers[completedIndex % customers.Count];

                int rentalDays = ((completedIndex + trip) % 3) + 1; // 1..3 ngày
                DateTime pickupExpected = trip == 0
                    ? today.AddDays(-48 + vIdx).AddHours(8)
                    : today.AddDays(-20 + vIdx).AddHours(9); // vIdx=13 -> today-7 + tối đa 3 ngày = today-4 <= today-3

                DateTime returnExpected = pickupExpected.AddDays(rentalDays);
                DateTime createdAt = pickupExpected.AddDays(-2).AddHours(2);
                DateTime confirmedAt = createdAt.AddMinutes(45);
                DateTime pickupActual = pickupExpected.AddMinutes(5);

                bool hasLateFee = completedIndex % 6 == 0;
                bool hasDamageFee = completedIndex % 9 == 4;
                bool useDepositOffset = completedIndex % 2 == 1;
                var cashOrTransfer = completedIndex % 4 == 0 ? PaymentMethod.BankTransfer : PaymentMethod.Cash;

                DateTime returnActual = hasLateFee
                    ? returnExpected.AddHours(3) // Trễ 3 giờ (> 30 phút ân hạn) -> 1 ngày phí trễ
                    : returnExpected.AddMinutes(-15);

                decimal unitPrice = vehicle.DailyPrice;
                decimal expectedRental = RentalPriceCalculator.CalculateExpectedRentalAmount(pickupExpected, returnExpected, unitPrice);
                decimal deposit = vehicle.DepositAmount;
                decimal lateFee = hasLateFee ? unitPrice : 0m;
                decimal damageFee = hasDamageFee ? 80_000m : 0m;

                var completedOrder = new RentalOrder
                {
                    OrderCode = NextOrderCode(createdAt),
                    UserId = customer.Id,
                    VehicleId = vehicle.Id,
                    PickupExpectedAt = pickupExpected,
                    ReturnExpectedAt = returnExpected,
                    PickupActualAt = pickupActual,
                    ReturnActualAt = returnActual,
                    RentalDays = rentalDays,
                    UnitPriceSnapshot = unitPrice,
                    ExpectedRentalAmount = expectedRental,
                    RequiredDeposit = deposit,
                    Status = RentalOrderStatus.Completed,
                    CancelSubType = CancelSubType.None,
                    HasUnreadCustomerUpdate = false,
                    CustomerNote = "Nhận xe đúng giờ tại quầy MotoRent.",
                    CreatedAt = createdAt
                };

                int baseOdo = 3_500 + (vIdx * 420) + (trip * 180);
                completedOrder.HandoverRecords.Add(new HandoverRecord
                {
                    HandoverType = HandoverType.Pickup,
                    HandoverAt = pickupActual,
                    OdometerKm = baseOdo,
                    FuelLevel = "Đầy bình (100%)",
                    VehicleCondition = "Xe hoạt động tốt, đủ 02 mũ bảo hiểm chuẩn và áo mưa, đã đối chiếu CCCD gắn chip & GPLX gốc.",
                    AdminId = admin.Id
                });

                completedOrder.HandoverRecords.Add(new HandoverRecord
                {
                    HandoverType = HandoverType.Return,
                    HandoverAt = returnActual,
                    OdometerKm = baseOdo + (rentalDays * 48),
                    FuelLevel = "Đầy bình (100%)",
                    VehicleCondition = hasDamageFee
                        ? "Xe vận hành tốt, trầy nhẹ ốp gương phải đã thỏa thuận phụ phí khắc phục."
                        : "Xe nguyên vẹn, máy êm, đầy đủ 02 mũ bảo hiểm và áo mưa.",
                    AdminId = admin.Id
                });

                // 1. Thu tiền đặt cọc giữ hộ lúc giao xe
                completedOrder.Payments.Add(new Payment
                {
                    PaymentType = PaymentType.Deposit,
                    Amount = deposit,
                    PaymentMethod = cashOrTransfer,
                    PaidAt = pickupActual,
                    Note = "Thu tiền đặt cọc giữ hộ khi bàn giao xe tại quầy.",
                    RecordedByAdminId = admin.Id
                });

                if (useDepositOffset)
                {
                    // Cấn trừ tiền thuê + phụ phí vào tiền cọc, hoàn lại phần dư (luôn > 0 vì deposit >= 1.000.000đ)
                    completedOrder.Payments.Add(new Payment
                    {
                        PaymentType = PaymentType.RentalFee,
                        Amount = expectedRental,
                        PaymentMethod = PaymentMethod.DepositOffset,
                        PaidAt = returnActual,
                        Note = "Cấn trừ tiền thuê xe từ tiền đặt cọc đang giữ.",
                        RecordedByAdminId = admin.Id
                    });

                    if (lateFee > 0m)
                    {
                        completedOrder.Payments.Add(new Payment
                        {
                            PaymentType = PaymentType.Surcharge,
                            SurchargeCategory = SurchargeCategory.LateFee,
                            Amount = lateFee,
                            PaymentMethod = PaymentMethod.DepositOffset,
                            PaidAt = returnActual,
                            Note = "Phí trả xe trễ hạn theo chu kỳ 24h (cấn trừ tiền cọc).",
                            RecordedByAdminId = admin.Id
                        });
                    }

                    if (damageFee > 0m)
                    {
                        completedOrder.Payments.Add(new Payment
                        {
                            PaymentType = PaymentType.Surcharge,
                            SurchargeCategory = SurchargeCategory.DamageOrLoss,
                            Amount = damageFee,
                            PaymentMethod = PaymentMethod.DepositOffset,
                            PaidAt = returnActual,
                            Note = "Phụ phí khắc phục trầy ốp gương (cấn trừ tiền cọc).",
                            RecordedByAdminId = admin.Id
                        });
                    }

                    decimal refundRemain = deposit - expectedRental - lateFee - damageFee;
                    completedOrder.Payments.Add(new Payment
                    {
                        PaymentType = PaymentType.DepositRefund,
                        Amount = refundRemain,
                        PaymentMethod = PaymentMethod.Cash,
                        PaidAt = returnActual,
                        Note = "Hoàn trả phần tiền đặt cọc còn dư cho khách hàng sau khi cấn trừ.",
                        RecordedByAdminId = admin.Id
                    });
                }
                else
                {
                    // Khách trả tiền thuê/phụ phí bằng tiền mặt hoặc chuyển khoản, hoàn nguyên 100% cọc
                    completedOrder.Payments.Add(new Payment
                    {
                        PaymentType = PaymentType.RentalFee,
                        Amount = expectedRental,
                        PaymentMethod = cashOrTransfer,
                        PaidAt = returnActual,
                        Note = "Thu tiền thuê xe trực tiếp tại quầy khi trả xe.",
                        RecordedByAdminId = admin.Id
                    });

                    if (lateFee > 0m)
                    {
                        completedOrder.Payments.Add(new Payment
                        {
                            PaymentType = PaymentType.Surcharge,
                            SurchargeCategory = SurchargeCategory.LateFee,
                            Amount = lateFee,
                            PaymentMethod = cashOrTransfer,
                            PaidAt = returnActual,
                            Note = "Thu phí trả xe trễ hạn theo chu kỳ 24h tại quầy.",
                            RecordedByAdminId = admin.Id
                        });
                    }

                    if (damageFee > 0m)
                    {
                        completedOrder.Payments.Add(new Payment
                        {
                            PaymentType = PaymentType.Surcharge,
                            SurchargeCategory = SurchargeCategory.DamageOrLoss,
                            Amount = damageFee,
                            PaymentMethod = cashOrTransfer,
                            PaidAt = returnActual,
                            Note = "Thu phụ phí khắc phục trầy ốp gương tại quầy.",
                            RecordedByAdminId = admin.Id
                        });
                    }

                    completedOrder.Payments.Add(new Payment
                    {
                        PaymentType = PaymentType.DepositRefund,
                        Amount = deposit,
                        PaymentMethod = cashOrTransfer,
                        PaidAt = returnActual,
                        Note = "Hoàn trả đầy đủ 100% tiền đặt cọc giữ hộ cho khách hàng.",
                        RecordedByAdminId = admin.Id
                    });
                }

                completedOrder.StatusHistories.Add(new OrderStatusHistory
                {
                    OldStatus = null,
                    NewStatus = RentalOrderStatus.Pending,
                    ChangedByUserId = customer.Id,
                    Note = "Khách hàng tạo yêu cầu đặt thuê xe trực tuyến.",
                    ChangedAt = createdAt
                });
                completedOrder.StatusHistories.Add(new OrderStatusHistory
                {
                    OldStatus = RentalOrderStatus.Pending,
                    NewStatus = RentalOrderStatus.Confirmed,
                    ChangedByUserId = admin.Id,
                    Note = "Quản trị viên đã xác nhận đơn và khóa lịch giữ xe.",
                    ChangedAt = confirmedAt
                });
                completedOrder.StatusHistories.Add(new OrderStatusHistory
                {
                    OldStatus = RentalOrderStatus.Confirmed,
                    NewStatus = RentalOrderStatus.InProgress,
                    ChangedByUserId = admin.Id,
                    Note = $"Đã bàn giao xe tại quầy và thu cọc {deposit:N0} đ.",
                    ChangedAt = pickupActual
                });
                completedOrder.StatusHistories.Add(new OrderStatusHistory
                {
                    OldStatus = RentalOrderStatus.InProgress,
                    NewStatus = RentalOrderStatus.Completed,
                    ChangedByUserId = admin.Id,
                    Note = useDepositOffset
                        ? "Hoàn tất nhận trả xe & chốt quyết toán (có áp dụng Cấn trừ tiền cọc)."
                        : "Hoàn tất nhận trả xe & chốt quyết toán thu/hoàn trực tiếp tại quầy.",
                    ChangedAt = returnActual
                });

                orders.Add(completedOrder);
            }
        }

        // =========================================================================
        // B. 5 ĐƠN INPROGRESS trên 5 chiếc xe riêng biệt availVehicles[14..18]
        // Đơn đầu tiên quá hạn trả > 4 giờ để demo cảnh báo cam & quyết toán phí trễ + DepositOffset
        // =========================================================================
        for (int i = 0; i < 5; i++)
        {
            var vehicle = availVehicles[14 + i];
            var customer = customers[10 + i];

            DateTime pickupExpected = i == 0
                ? today.AddDays(-2).AddHours(9)
                : today.AddDays(-1).AddHours(8 + i);

            DateTime returnExpected = i == 0
                ? today.AddDays(-1).AddHours(15) // Luôn quá hạn trả > 4 giờ ở mọi thời điểm trong ngày
                : today.AddDays(2).AddHours(17);

            int rentalDays = RentalPriceCalculator.CalculateRentalDays(pickupExpected, returnExpected);
            decimal expectedRental = RentalPriceCalculator.CalculateExpectedRentalAmount(pickupExpected, returnExpected, vehicle.DailyPrice);
            DateTime createdAt = pickupExpected.AddDays(-1).AddHours(-2);
            DateTime confirmedAt = createdAt.AddMinutes(30);
            DateTime pickupActual = pickupExpected.AddMinutes(5);

            var inProgressOrder = new RentalOrder
            {
                OrderCode = NextOrderCode(createdAt),
                UserId = customer.Id,
                VehicleId = vehicle.Id,
                PickupExpectedAt = pickupExpected,
                ReturnExpectedAt = returnExpected,
                PickupActualAt = pickupActual,
                RentalDays = rentalDays,
                UnitPriceSnapshot = vehicle.DailyPrice,
                ExpectedRentalAmount = expectedRental,
                RequiredDeposit = vehicle.DepositAmount,
                Status = RentalOrderStatus.InProgress,
                CancelSubType = CancelSubType.None,
                HasUnreadCustomerUpdate = false,
                CustomerNote = i == 0
                    ? "Đi công tác huyện Đại Từ, dự kiến chiều trả xe."
                    : "Thuê xe đi lại nội thành Thái Nguyên.",
                CreatedAt = createdAt
            };

            inProgressOrder.HandoverRecords.Add(new HandoverRecord
            {
                HandoverType = HandoverType.Pickup,
                HandoverAt = pickupActual,
                OdometerKm = 6_200 + (i * 310),
                FuelLevel = "Đầy bình (100%)",
                VehicleCondition = "Xe hoạt động hoàn hảo, kèm 02 mũ bảo hiểm chuẩn + áo mưa, đã đối chiếu CCCD gắn chip & GPLX gốc.",
                AdminId = admin.Id
            });

            inProgressOrder.Payments.Add(new Payment
            {
                PaymentType = PaymentType.Deposit,
                Amount = vehicle.DepositAmount,
                PaymentMethod = PaymentMethod.Cash,
                PaidAt = pickupActual,
                Note = "Thu tiền đặt cọc giữ hộ khi bàn giao xe tại quầy.",
                RecordedByAdminId = admin.Id
            });

            inProgressOrder.StatusHistories.Add(new OrderStatusHistory
            {
                OldStatus = null,
                NewStatus = RentalOrderStatus.Pending,
                ChangedByUserId = customer.Id,
                Note = "Khách hàng tạo yêu cầu đặt thuê xe trực tuyến.",
                ChangedAt = createdAt
            });
            inProgressOrder.StatusHistories.Add(new OrderStatusHistory
            {
                OldStatus = RentalOrderStatus.Pending,
                NewStatus = RentalOrderStatus.Confirmed,
                ChangedByUserId = admin.Id,
                Note = "Quản trị viên đã xác nhận đơn và khóa lịch giữ xe.",
                ChangedAt = confirmedAt
            });
            inProgressOrder.StatusHistories.Add(new OrderStatusHistory
            {
                OldStatus = RentalOrderStatus.Confirmed,
                NewStatus = RentalOrderStatus.InProgress,
                ChangedByUserId = admin.Id,
                Note = $"Đã bàn giao xe tại quầy và thu cọc {vehicle.DepositAmount:N0} đ.",
                ChangedAt = pickupActual
            });

            orders.Add(inProgressOrder);
        }

        // =========================================================================
        // C. 8 ĐƠN CONFIRMED trên 8 chiếc xe riêng biệt availVehicles[1..8]
        // (1 quá hạn No-show, 2 có CancelRequest Pending, 5 sắp nhận trong đó nguyenvana bật chấm đỏ)
        // =========================================================================
        var nearPickup = now.AddHours(2);
        if (nearPickup.TimeOfDay < TimeSpan.FromHours(7))
        {
            nearPickup = nearPickup.Date.AddHours(7);
        }
        else if (nearPickup.TimeOfDay > TimeSpan.FromHours(21))
        {
            nearPickup = nearPickup.Date.AddDays(1).AddHours(7);
        }

        var confirmedSpecs = new (Vehicle Vehicle, User Customer, DateTime Pickup, DateTime Return, bool UnreadCustomer, bool AddCancelReq, string? Reason)[]
        {
            // 1. Quá hạn No-show (> 2 giờ ở mọi thời điểm chạy)
            (availVehicles[1], customers[15], today.AddDays(-1).AddHours(14), today.AddDays(1).AddHours(14), false, false, null),
            // 2. Có CancelRequest Pending sát giờ (< 24h)
            (availVehicles[2], customers[16], nearPickup, nearPickup.AddDays(1), false, true, "Lịch học thực hành thay đổi đột xuất, xin cửa hàng hỗ trợ hủy lịch."),
            // 3. Có CancelRequest Pending trước > 24h
            (availVehicles[3], customers[17], today.AddDays(4).AddHours(9), today.AddDays(6).AddHours(9), false, true, "Đoàn dời kế hoạch đi Hồ Núi Cốc sang tuần sau nên xin hủy đơn đã đặt."),
            // 4. Đơn của Nguyễn Văn A bật HasUnreadCustomerUpdate = true để hiện chấm đỏ thông báo
            (availVehicles[4], customerA, today.AddDays(3).AddHours(8), today.AddDays(5).AddHours(8), true, false, null),
            // 5..8. 4 đơn Confirmed sắp nhận khác trên các xe riêng biệt
            (availVehicles[5], customers[18], today.AddDays(2).AddHours(9), today.AddDays(3).AddHours(17), false, false, null),
            (availVehicles[6], customers[19], today.AddDays(4).AddHours(10), today.AddDays(6).AddHours(10), false, false, null),
            (availVehicles[7], customers[20], today.AddDays(6).AddHours(8), today.AddDays(8).AddHours(8), false, false, null),
            (availVehicles[8], customers[21], today.AddDays(7).AddHours(9), today.AddDays(9).AddHours(9), false, false, null)
        };

        foreach (var spec in confirmedSpecs)
        {
            int rentalDays = RentalPriceCalculator.CalculateRentalDays(spec.Pickup, spec.Return);
            decimal expectedRental = RentalPriceCalculator.CalculateExpectedRentalAmount(spec.Pickup, spec.Return, spec.Vehicle.DailyPrice);
            DateTime createdAt = spec.Pickup < today ? spec.Pickup.AddDays(-1).AddHours(-3) : today.AddHours(-6);
            DateTime confirmedAt = createdAt.AddMinutes(25);

            var confirmedOrder = new RentalOrder
            {
                OrderCode = NextOrderCode(createdAt),
                UserId = spec.Customer.Id,
                VehicleId = spec.Vehicle.Id,
                PickupExpectedAt = spec.Pickup,
                ReturnExpectedAt = spec.Return,
                RentalDays = rentalDays,
                UnitPriceSnapshot = spec.Vehicle.DailyPrice,
                ExpectedRentalAmount = expectedRental,
                RequiredDeposit = spec.Vehicle.DepositAmount,
                Status = RentalOrderStatus.Confirmed,
                CancelSubType = CancelSubType.None,
                HasUnreadCustomerUpdate = spec.UnreadCustomer,
                CustomerNote = "Nhờ cửa hàng chuẩn bị sẵn 02 mũ bảo hiểm nửa đầu.",
                CreatedAt = createdAt
            };

            confirmedOrder.StatusHistories.Add(new OrderStatusHistory
            {
                OldStatus = null,
                NewStatus = RentalOrderStatus.Pending,
                ChangedByUserId = spec.Customer.Id,
                Note = "Khách hàng tạo yêu cầu đặt thuê xe trực tuyến.",
                ChangedAt = createdAt
            });
            confirmedOrder.StatusHistories.Add(new OrderStatusHistory
            {
                OldStatus = RentalOrderStatus.Pending,
                NewStatus = RentalOrderStatus.Confirmed,
                ChangedByUserId = admin.Id,
                Note = "Quản trị viên đã xác nhận đơn và khóa lịch giữ xe.",
                ChangedAt = confirmedAt
            });

            if (spec.AddCancelReq && spec.Reason is not null)
            {
                confirmedOrder.CancelRequests.Add(new CancelRequest
                {
                    Reason = spec.Reason,
                    Status = CancelRequestStatus.Pending,
                    IsWithin24Hours = spec.Pickup - now.AddMinutes(-40) < TimeSpan.FromHours(24),
                    RequestedAt = now.AddMinutes(-40)
                });
            }

            orders.Add(confirmedOrder);
        }

        // =========================================================================
        // D. 10 ĐƠN PENDING (today+2 .. today+12, tối đa 1 đơn Pending/khách)
        // Trên availVehicles[0] có 2 cặp đơn chồng lịch (nguyenvana & tranthib; khach03 & khach04) để demo chống trùng lịch
        // =========================================================================
        var pendingSpecs = new (Vehicle Vehicle, User Customer, DateTime Pickup, DateTime Return, string Note)[]
        {
            // Cặp chồng lịch #1 trên availVehicles[0]: nguyenvana & tranthib cùng đặt today+2 08:00 -> today+4 08:00
            (availVehicles[0], customerA, today.AddDays(2).AddHours(8), today.AddDays(4).AddHours(8), "Mình đến nhận xe đúng 08:00 sáng, nhờ shop chuẩn bị 2 mũ bảo hiểm."),
            (availVehicles[0], customerB, today.AddDays(2).AddHours(8), today.AddDays(4).AddHours(8), "Thuê xe Wave Alpha đi thực tập 2 ngày tại TP. Thái Nguyên."),
            // Cặp chồng lịch #2 trên availVehicles[0]: khach03 & khach04 cùng đặt today+6 08:00 -> today+8 08:00
            (availVehicles[0], customers[2], today.AddDays(6).AddHours(8), today.AddDays(8).AddHours(8), "Đặt xe đi công việc cuối tuần."),
            (availVehicles[0], customers[3], today.AddDays(6).AddHours(8), today.AddDays(8).AddHours(8), "Cần xe tiết kiệm xăng đi lại quanh trường ĐH CNTT&TT."),
            // 6 đơn Pending còn lại rải từ today+3 đến today+12 trên availVehicles[9..13]
            (availVehicles[9], customers[4], today.AddDays(3).AddHours(9), today.AddDays(5).AddHours(9), "Nhận xe buổi sáng tại quầy Z115."),
            (availVehicles[10], customers[5], today.AddDays(4).AddHours(8), today.AddDays(6).AddHours(18), "Đi tham quan đồi chè Tân Cương cùng bạn."),
            (availVehicles[11], customers[6], today.AddDays(5).AddHours(9), today.AddDays(7).AddHours(9), "Cần xe cốp rộng để vừa balo laptop."),
            (availVehicles[12], customers[7], today.AddDays(7).AddHours(8), today.AddDays(9).AddHours(17), "Nhận xe đầu giờ sáng, có sẵn CCCD gắn chip và GPLX A1."),
            (availVehicles[13], customers[8], today.AddDays(8).AddHours(9), today.AddDays(10).AddHours(18), "Thuê Winner X đi Hồ Núi Cốc 3 ngày."),
            (availVehicles[9], customers[9], today.AddDays(10).AddHours(8), today.AddDays(12).AddHours(8), "Đặt trước lịch xe tuần tới.")
        };

        for (int pIdx = 0; pIdx < pendingSpecs.Length; pIdx++)
        {
            var spec = pendingSpecs[pIdx];
            int rentalDays = RentalPriceCalculator.CalculateRentalDays(spec.Pickup, spec.Return);
            decimal expectedRental = RentalPriceCalculator.CalculateExpectedRentalAmount(spec.Pickup, spec.Return, spec.Vehicle.DailyPrice);
            DateTime createdAt = now.AddMinutes(-(120 - (pIdx * 10)));

            var pendingOrder = new RentalOrder
            {
                OrderCode = NextOrderCode(createdAt),
                UserId = spec.Customer.Id,
                VehicleId = spec.Vehicle.Id,
                PickupExpectedAt = spec.Pickup,
                ReturnExpectedAt = spec.Return,
                RentalDays = rentalDays,
                UnitPriceSnapshot = spec.Vehicle.DailyPrice,
                ExpectedRentalAmount = expectedRental,
                RequiredDeposit = spec.Vehicle.DepositAmount,
                Status = RentalOrderStatus.Pending,
                CancelSubType = CancelSubType.None,
                HasUnreadCustomerUpdate = false,
                CustomerNote = spec.Note,
                CreatedAt = createdAt
            };

            pendingOrder.StatusHistories.Add(new OrderStatusHistory
            {
                OldStatus = null,
                NewStatus = RentalOrderStatus.Pending,
                ChangedByUserId = spec.Customer.Id,
                Note = "Khách hàng tạo yêu cầu đặt thuê xe trực tuyến.",
                ChangedAt = createdAt
            });

            orders.Add(pendingOrder);
        }

        // =========================================================================
        // E. 9 ĐƠN CANCELLED & REJECTED:
        // CustomerSelfCancelled (2), ApprovedCancelRequest (2), AdminCancelled (1),
        // ExpiredPending (2), NoShow (1), Rejected (1)
        // =========================================================================
        var closedSpecs = new (Vehicle Vehicle, User Customer, DateTime Pickup, DateTime Return, RentalOrderStatus Status, CancelSubType SubType, string Reason, bool LateWarning)[]
        {
            (availVehicles[9], customers[22], today.AddDays(3).AddHours(8), today.AddDays(4).AddHours(8), RentalOrderStatus.Cancelled, CancelSubType.CustomerSelfCancelled, "Khách hàng chủ động hủy đơn khi đang chờ xác nhận (Miễn phí 0đ).", false),
            (availVehicles[10], customers[23], today.AddDays(5).AddHours(9), today.AddDays(6).AddHours(17), RentalOrderStatus.Cancelled, CancelSubType.CustomerSelfCancelled, "Khách hàng chủ động hủy đơn khi đang chờ xác nhận (Miễn phí 0đ).", false),
            (availVehicles[11], customers[24], today.AddDays(-5).AddHours(9), today.AddDays(-3).AddHours(9), RentalOrderStatus.Cancelled, CancelSubType.ApprovedCancelRequest, "Đồng ý yêu cầu hủy trước hạn của khách hàng (Miễn phí 0đ).", false),
            (availVehicles[12], customers[25], today.AddDays(-4).AddHours(8), today.AddDays(-2).AddHours(8), RentalOrderStatus.Cancelled, CancelSubType.ApprovedCancelRequest, "Đồng ý yêu cầu hủy sát giờ (<24h) do khách báo ốm đột xuất.", true),
            (availVehicles[13], customers[26], today.AddDays(-7).AddHours(9), today.AddDays(-5).AddHours(9), RentalOrderStatus.Cancelled, CancelSubType.AdminCancelled, "Cửa hàng chủ động hủy đơn do xe cần kiểm tra phanh định kỳ đột xuất.", false),
            (availVehicles[1], customers[27], today.AddDays(-10).AddHours(8), today.AddDays(-9).AddHours(8), RentalOrderStatus.Cancelled, CancelSubType.ExpiredPending, "Đơn tự động đóng do quá thời gian nhận xe dự kiến mà chưa được xác nhận.", false),
            (availVehicles[2], customers[28], today.AddDays(-6).AddHours(9), today.AddDays(-5).AddHours(9), RentalOrderStatus.Cancelled, CancelSubType.ExpiredPending, "Đơn tự động đóng do quá thời gian nhận xe dự kiến mà chưa được xác nhận.", false),
            (availVehicles[3], customers[29], today.AddDays(-8).AddHours(9), today.AddDays(-6).AddHours(9), RentalOrderStatus.Cancelled, CancelSubType.NoShow, "Khách hàng không đến nhận xe quá 2 giờ sau giờ hẹn nhận (No-show).", true),
            (availVehicles[4], customers[22], today.AddDays(4).AddHours(14), today.AddDays(6).AddHours(14), RentalOrderStatus.Rejected, CancelSubType.None, "Từ chối đơn do xe đã được ưu tiên giữ lịch cho đoàn khách đặt trước.", false)
        };

        foreach (var spec in closedSpecs)
        {
            int rentalDays = RentalPriceCalculator.CalculateRentalDays(spec.Pickup, spec.Return);
            decimal expectedRental = RentalPriceCalculator.CalculateExpectedRentalAmount(spec.Pickup, spec.Return, spec.Vehicle.DailyPrice);
            DateTime createdAt = spec.Pickup < today ? spec.Pickup.AddDays(-2) : today.AddDays(-1).AddHours(10);
            DateTime closedAt = spec.Pickup < today ? spec.Pickup.AddHours(3) : today.AddHours(-2);
            DateTime cancelRequestedAt = spec.Pickup.AddHours(spec.LateWarning ? -2 : -30);
            if (spec.SubType == CancelSubType.ApprovedCancelRequest)
            {
                closedAt = cancelRequestedAt.AddMinutes(30);
            }

            var closedOrder = new RentalOrder
            {
                OrderCode = NextOrderCode(createdAt),
                UserId = spec.Customer.Id,
                VehicleId = spec.Vehicle.Id,
                PickupExpectedAt = spec.Pickup,
                ReturnExpectedAt = spec.Return,
                RentalDays = rentalDays,
                UnitPriceSnapshot = spec.Vehicle.DailyPrice,
                ExpectedRentalAmount = expectedRental,
                RequiredDeposit = spec.Vehicle.DepositAmount,
                Status = spec.Status,
                CancelSubType = spec.SubType,
                HasUnreadCustomerUpdate = false,
                RejectOrCancelReason = spec.Reason,
                CreatedAt = createdAt
            };

            closedOrder.StatusHistories.Add(new OrderStatusHistory
            {
                OldStatus = null,
                NewStatus = RentalOrderStatus.Pending,
                ChangedByUserId = spec.Customer.Id,
                Note = "Khách hàng tạo yêu cầu đặt thuê xe trực tuyến.",
                ChangedAt = createdAt
            });

            if (spec.SubType is CancelSubType.ApprovedCancelRequest or CancelSubType.AdminCancelled or CancelSubType.NoShow)
            {
                DateTime confirmedAt = createdAt.AddMinutes(30);
                closedOrder.StatusHistories.Add(new OrderStatusHistory
                {
                    OldStatus = RentalOrderStatus.Pending,
                    NewStatus = RentalOrderStatus.Confirmed,
                    ChangedByUserId = admin.Id,
                    Note = "Quản trị viên đã xác nhận đơn và khóa lịch giữ xe.",
                    ChangedAt = confirmedAt
                });

                if (spec.SubType == CancelSubType.ApprovedCancelRequest)
                {
                    closedOrder.CancelRequests.Add(new CancelRequest
                    {
                        Reason = "Xin hủy đơn do thay đổi lịch trình cá nhân.",
                        Status = CancelRequestStatus.Approved,
                        IsWithin24Hours = spec.Pickup - cancelRequestedAt < TimeSpan.FromHours(24),
                        RequestedAt = cancelRequestedAt,
                        ProcessedAt = closedAt,
                        ProcessedByAdminId = admin.Id,
                        AdminResponseNote = spec.Reason
                    });
                }

                closedOrder.StatusHistories.Add(new OrderStatusHistory
                {
                    OldStatus = RentalOrderStatus.Confirmed,
                    NewStatus = RentalOrderStatus.Cancelled,
                    ChangedByUserId = admin.Id,
                    Note = spec.Reason,
                    ChangedAt = closedAt
                });
            }
            else if (spec.SubType == CancelSubType.CustomerSelfCancelled)
            {
                closedOrder.StatusHistories.Add(new OrderStatusHistory
                {
                    OldStatus = RentalOrderStatus.Pending,
                    NewStatus = RentalOrderStatus.Cancelled,
                    ChangedByUserId = spec.Customer.Id,
                    Note = spec.Reason,
                    ChangedAt = closedAt
                });
            }
            else if (spec.SubType == CancelSubType.ExpiredPending)
            {
                closedOrder.StatusHistories.Add(new OrderStatusHistory
                {
                    OldStatus = RentalOrderStatus.Pending,
                    NewStatus = RentalOrderStatus.Cancelled,
                    ChangedByUserId = null,
                    Note = spec.Reason,
                    ChangedAt = closedAt
                });
            }
            else
            {
                closedOrder.StatusHistories.Add(new OrderStatusHistory
                {
                    OldStatus = RentalOrderStatus.Pending,
                    NewStatus = RentalOrderStatus.Rejected,
                    ChangedByUserId = admin.Id,
                    Note = spec.Reason,
                    ChangedAt = closedAt
                });
            }

            orders.Add(closedOrder);
        }

        // Giá/cọc xe mẫu có thể đã được quản trị viên sửa trước khi nâng cấp dữ liệu.
        // Không tự đổi cấu hình đó hoặc lưu giao dịch demo có số tiền 0/âm.
        if (orders.Any(order => order.Payments.Any(payment => payment.Amount <= 0m)))
        {
            logger.LogInformation("DbInitializer: Bỏ qua đơn mẫu vì giá thuê/tiền cọc hiện tại không phù hợp các kịch bản quyết toán mẫu.");
            return;
        }

        foreach (var spec in closedSpecs.Where(spec => spec.LateWarning))
        {
            spec.Customer.LateCancelOrNoShowCount += 1;
        }

        db.RentalOrders.AddRange(orders);
        await db.SaveChangesAsync();
        logger.LogInformation("DbInitializer: Đã khởi tạo thành công {OrderCount} đơn thuê mẫu đa trạng thái.", orders.Count);
    }
}
