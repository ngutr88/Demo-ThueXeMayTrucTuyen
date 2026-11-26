using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Common;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Account;

namespace MotoRent.Web.Services.Implementations;

public class AuthService : IAuthService
{
    private readonly MotoRentDbContext _db;
    private readonly PasswordHasher<User> _passwordHasher;
    private readonly RentalPolicyOptions _policy;

    public AuthService(MotoRentDbContext db, IOptions<RentalPolicyOptions> policyOptions)
    {
        _db = db;
        _passwordHasher = new PasswordHasher<User>();
        _policy = policyOptions.Value;
    }

    public async Task<ServiceResult<User>> RegisterCustomerAsync(RegisterVm model)
    {
        var normalizedEmail = model.Email.Trim().ToLowerInvariant();
        var normalizedPhone = NormalizePhone(model.PhoneNumber);

        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail))
        {
            return ServiceResult<User>.Fail("Email này đã được sử dụng. Vui lòng dùng Email khác hoặc đăng nhập.", "DUPLICATE_EMAIL");
        }

        if (await _db.Users.AnyAsync(u => u.PhoneNumber == normalizedPhone))
        {
            return ServiceResult<User>.Fail("Số điện thoại này đã được đăng ký cho tài khoản khác.", "DUPLICATE_PHONE");
        }

        var user = new User
        {
            FullName = model.FullName.Trim(),
            Email = normalizedEmail,
            PhoneNumber = normalizedPhone,
            Role = UserRole.Customer,
            IsActive = true,
            CreatedAt = VietnamTime.Now
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, model.Password);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return ServiceResult<User>.Ok(user, "Đăng ký tài khoản thành công!");
    }

    public async Task<ServiceResult<User>> ValidateLoginAsync(string email, string password)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

        if (user is null)
        {
            return ServiceResult<User>.Fail("Email hoặc mật khẩu không chính xác.", "INVALID_CREDENTIALS");
        }

        if (!user.IsActive)
        {
            return ServiceResult<User>.Fail("Tài khoản của bạn đã bị vô hiệu hóa. Vui lòng liên hệ cửa hàng.", "ACCOUNT_DISABLED");
        }

        var now = VietnamTime.Now;
        if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > now)
        {
            var remainingMinutes = Math.Max(1, (int)Math.Ceiling((user.LockoutEnd.Value - now).TotalMinutes));
            return ServiceResult<User>.Fail(
                $"Tài khoản đang bị tạm khóa do nhập sai mật khẩu nhiều lần. Vui lòng thử lại sau {remainingMinutes} phút.",
                "ACCOUNT_LOCKED_OUT");
        }

        var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            // Nếu khóa cũ đã hết hạn thì bắt đầu chu kỳ đếm lại từ 1
            if (user.LockoutEnd.HasValue && user.LockoutEnd.Value <= now)
            {
                user.FailedLoginCount = 0;
                user.LockoutEnd = null;
            }

            user.FailedLoginCount += 1;
            if (user.FailedLoginCount >= _policy.MaxFailedLoginAttempts)
            {
                user.LockoutEnd = now.AddMinutes(_policy.LockoutMinutes);
                await _db.SaveChangesAsync();
                return ServiceResult<User>.Fail(
                    $"Bạn đã nhập sai mật khẩu {_policy.MaxFailedLoginAttempts} lần liên tiếp. Tài khoản tạm khóa trong {_policy.LockoutMinutes} phút.",
                    "ACCOUNT_LOCKED_OUT");
            }

            await _db.SaveChangesAsync();
            return ServiceResult<User>.Fail("Email hoặc mật khẩu không chính xác.", "INVALID_CREDENTIALS");
        }

        if (user.FailedLoginCount > 0 || user.LockoutEnd.HasValue || verifyResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
            if (verifyResult == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash = _passwordHasher.HashPassword(user, password);
            }
            await _db.SaveChangesAsync();
        }

        return ServiceResult<User>.Ok(user, "Đăng nhập thành công.");
    }

    public Task<User?> GetUserByIdAsync(int userId) =>
        _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);

    public async Task<ServiceResult> UpdateProfileAsync(int userId, ProfileVm model)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return ServiceResult.Fail("Không tìm thấy tài khoản.", "NOT_FOUND");
        }

        var normalizedPhone = NormalizePhone(model.PhoneNumber);
        if (await _db.Users.AnyAsync(u => u.Id != userId && u.PhoneNumber == normalizedPhone))
        {
            return ServiceResult.Fail("Số điện thoại này đang được sử dụng bởi một tài khoản khác.", "DUPLICATE_PHONE");
        }

        user.FullName = model.FullName.Trim();
        user.PhoneNumber = normalizedPhone;
        user.Address = string.IsNullOrWhiteSpace(model.Address) ? null : model.Address.Trim();
        user.DriverLicenseNo = string.IsNullOrWhiteSpace(model.DriverLicenseNo) ? null : model.DriverLicenseNo.Trim();

        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Đã cập nhật thông tin hồ sơ cá nhân thành công.");
    }

    public async Task<ServiceResult> ChangePasswordAsync(int userId, ChangePasswordVm model)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return ServiceResult.Fail("Không tìm thấy tài khoản.", "NOT_FOUND");
        }

        var verify = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, model.CurrentPassword);
        if (verify == PasswordVerificationResult.Failed)
        {
            return ServiceResult.Fail("Mật khẩu hiện tại không chính xác.", "INVALID_CURRENT_PASSWORD");
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, model.NewPassword);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok("Đổi mật khẩu thành công.");
    }

    private static string NormalizePhone(string phone)
    {
        var trimmed = phone.Trim().Replace(" ", "");
        if (trimmed.StartsWith("+84"))
        {
            return "0" + trimmed[3..];
        }
        return trimmed;
    }
}
