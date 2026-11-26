using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;

namespace MotoRent.Web.Data.Seed;

/// <summary>
/// Khởi tạo dữ liệu nền tảng (FR-05: Tài khoản Admin tạo sẵn + Danh mục 4 loại xe & tài khoản khách mẫu).
/// Sẽ được mở rộng lên đủ 20 xe, 30 khách, 60 đơn ngày tương đối & 20 FAQ ở các giai đoạn tiếp theo.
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

        // 1. Seed Admin & Sample Customers (Idempotent)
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

        // 2. Seed 4 loại xe nền tảng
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
        }

        await db.SaveChangesAsync();
        logger.LogInformation("DbInitializer: Đã kiểm tra và khởi tạo dữ liệu nền tảng thành công.");
    }
}
