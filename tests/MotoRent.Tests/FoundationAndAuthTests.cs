using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Implementations;
using MotoRent.Web.ViewModels.Account;

namespace MotoRent.Tests;

public class FoundationAndAuthTests
{
    private static MotoRentDbContext CreateInMemoryDb()
    {
        var opts = new DbContextOptionsBuilder<MotoRentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new MotoRentDbContext(opts);
    }

    private static AuthService CreateAuthService(MotoRentDbContext db)
    {
        var policy = Options.Create(new RentalPolicyOptions
        {
            MaxFailedLoginAttempts = 5,
            LockoutMinutes = 15
        });
        return new AuthService(db, policy);
    }

    [Fact]
    public void TC08_TC09_RentalPriceCalculator_UsesIntegerMinutesWithoutFloatDrift()
    {
        var pickup = new DateTime(2026, 12, 10, 8, 0, 0);

        // TC-08: Đúng 48 giờ (2.880 phút) -> đúng 2 ngày
        Assert.Equal(2, RentalPriceCalculator.CalculateRentalDays(pickup, pickup.AddHours(48)));
        Assert.Equal(300_000m, RentalPriceCalculator.CalculateExpectedRentalAmount(pickup, pickup.AddHours(48), 150_000m));

        // TC-09: 50 giờ (3.000 phút) -> làm tròn lên 3 ngày
        Assert.Equal(3, RentalPriceCalculator.CalculateRentalDays(pickup, pickup.AddHours(50)));
        Assert.Equal(450_000m, RentalPriceCalculator.CalculateExpectedRentalAmount(pickup, pickup.AddHours(50), 150_000m));

        // 24 giờ + 1 phút -> 2 ngày; 10 giờ -> tối thiểu 1 ngày
        Assert.Equal(2, RentalPriceCalculator.CalculateRentalDays(pickup, pickup.AddMinutes(1441)));
        Assert.Equal(1, RentalPriceCalculator.CalculateRentalDays(pickup, pickup.AddHours(10)));
    }

    [Fact]
    public void TC15_IsOverlapping_HalfOpenIntervalAllowsTouchingBoundary()
    {
        var aStart = new DateTime(2026, 12, 14, 8, 0, 0);
        var aEnd = new DateTime(2026, 12, 15, 10, 0, 0);
        var bStart = new DateTime(2026, 12, 15, 10, 0, 0);
        var bEnd = new DateTime(2026, 12, 16, 10, 0, 0);

        // Đơn A trả 10:00, Đơn B nhận 10:00 -> KHÔNG trùng
        Assert.False(RentalPriceCalculator.IsOverlapping(aStart, aEnd, bStart, bEnd));

        // Chồng 1 phút (09:59) -> TRÙNG
        Assert.True(RentalPriceCalculator.IsOverlapping(aStart, aEnd, bStart.AddMinutes(-1), bEnd));
    }

    [Fact]
    public void BR13_LateReturnFee_Respects30MinuteGraceAndRounds24h()
    {
        var expected = new DateTime(2026, 12, 12, 8, 0, 0);
        Assert.Equal(0m, RentalPriceCalculator.CalculateSuggestedLateFee(expected, expected.AddMinutes(25), 150_000m, 30));
        Assert.Equal(150_000m, RentalPriceCalculator.CalculateSuggestedLateFee(expected, expected.AddHours(4), 150_000m, 30));
        Assert.Equal(300_000m, RentalPriceCalculator.CalculateSuggestedLateFee(expected, expected.AddHours(26), 150_000m, 30));
    }

    [Fact]
    public void TC07_LicensePlateMasker_PreservesDotForGuestAndShowsFullWhenAuthorized()
    {
        Assert.Equal("20B1-***.45", LicensePlateMasker.Mask("20B1-123.45", canViewFull: false));
        Assert.Equal("20MĐ1-***.92", LicensePlateMasker.Mask("20MĐ1-678.92", canViewFull: false));
        Assert.Equal("20B1-123.45", LicensePlateMasker.Mask("20B1-123.45", canViewFull: true));
    }

    [Fact]
    public async Task TC01_TC02_RegisterCustomer_HashesPasswordAndBlocksDuplicates()
    {
        await using var db = CreateInMemoryDb();
        var auth = CreateAuthService(db);

        var res1 = await auth.RegisterCustomerAsync(new RegisterVm
        {
            FullName = "Khách Thử Nghiệm",
            Email = "khachmoi@test.vn",
            PhoneNumber = "0912345678",
            Password = "Password@123",
            ConfirmPassword = "Password@123"
        });

        Assert.True(res1.Success);
        Assert.NotNull(res1.Data);
        Assert.Equal(UserRole.Customer, res1.Data!.Role);
        Assert.NotEqual("Password@123", res1.Data.PasswordHash);

        var dupEmail = await auth.RegisterCustomerAsync(new RegisterVm
        {
            FullName = "Người Khác",
            Email = "KHACHMOI@test.vn",
            PhoneNumber = "0999888777",
            Password = "Password@123",
            ConfirmPassword = "Password@123"
        });
        Assert.False(dupEmail.Success);
        Assert.Equal("DUPLICATE_EMAIL", dupEmail.ErrorCode);

        var dupPhone = await auth.RegisterCustomerAsync(new RegisterVm
        {
            FullName = "Người Khác 2",
            Email = "khach2@test.vn",
            PhoneNumber = "+84912345678",
            Password = "Password@123",
            ConfirmPassword = "Password@123"
        });
        Assert.False(dupPhone.Success);
        Assert.Equal("DUPLICATE_PHONE", dupPhone.ErrorCode);
    }

    [Fact]
    public async Task TC03_ValidateLogin_LocksAccountAfter5FailedAttempts()
    {
        await using var db = CreateInMemoryDb();
        var auth = CreateAuthService(db);

        await auth.RegisterCustomerAsync(new RegisterVm
        {
            FullName = "Khách Khóa Tạm",
            Email = "locktest@test.vn",
            PhoneNumber = "0911222333",
            Password = "Correct@123",
            ConfirmPassword = "Correct@123"
        });

        for (int i = 1; i <= 5; i++)
        {
            var fail = await auth.ValidateLoginAsync("locktest@test.vn", "WrongPass");
            Assert.False(fail.Success);
            if (i == 5)
            {
                Assert.Equal("ACCOUNT_LOCKED_OUT", fail.ErrorCode);
            }
        }

        // Lần thứ 6 nhập ĐÚNG mật khẩu vẫn phải bị từ chối do đang trong 15 phút khóa tạm
        var blockedEvenWithRightPass = await auth.ValidateLoginAsync("locktest@test.vn", "Correct@123");
        Assert.False(blockedEvenWithRightPass.Success);
        Assert.Equal("ACCOUNT_LOCKED_OUT", blockedEvenWithRightPass.ErrorCode);
    }

    [Fact]
    public async Task TC04_UpdateProfileAndChangePassword_WorksEndToEnd()
    {
        await using var db = CreateInMemoryDb();
        var auth = CreateAuthService(db);

        var reg = await auth.RegisterCustomerAsync(new RegisterVm
        {
            FullName = "Tên Ban Đầu",
            Email = "profile@test.vn",
            PhoneNumber = "0933444555",
            Password = "OldPass@123",
            ConfirmPassword = "OldPass@123"
        });

        int userId = reg.Data!.Id;

        var upd = await auth.UpdateProfileAsync(userId, new ProfileVm
        {
            FullName = "Tên Đã Đổi",
            Email = "profile@test.vn",
            PhoneNumber = "0933444666",
            Address = "TP. Thái Nguyên",
            DriverLicenseNo = "2001998877"
        });
        Assert.True(upd.Success);

        var changePwd = await auth.ChangePasswordAsync(userId, new ChangePasswordVm
        {
            CurrentPassword = "OldPass@123",
            NewPassword = "NewPass@456",
            ConfirmNewPassword = "NewPass@456"
        });
        Assert.True(changePwd.Success);

        Assert.False((await auth.ValidateLoginAsync("profile@test.vn", "OldPass@123")).Success);
        Assert.True((await auth.ValidateLoginAsync("profile@test.vn", "NewPass@456")).Success);
    }

    [Fact]
    public async Task TC25_AdminDashboard_RedirectsAnonymousToLogin()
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

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp = await client.GetAsync("/Admin/Dashboard");

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Contains("/Account/Login", resp.Headers.Location?.ToString() ?? string.Empty);
    }
}
