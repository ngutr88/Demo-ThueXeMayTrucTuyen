using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Account;

namespace MotoRent.Web.Controllers;

public class AccountController : Controller
{
    private readonly IAuthService _authService;

    public AccountController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToHomeByRole();
        }

        return View(new RegisterVm { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Register(RegisterVm model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _authService.RegisterCustomerAsync(model);
        if (!result.Success || result.Data is null)
        {
            if (result.ErrorCode == "DUPLICATE_EMAIL")
            {
                ModelState.AddModelError(nameof(model.Email), result.Message);
            }
            else if (result.ErrorCode == "DUPLICATE_PHONE")
            {
                ModelState.AddModelError(nameof(model.PhoneNumber), result.Message);
            }
            else
            {
                ModelState.AddModelError(string.Empty, result.Message);
            }
            return View(model);
        }

        await SignInUserAsync(result.Data, isPersistent: false);
        TempData["SuccessMessage"] = "Chào mừng bạn đến với MotoRent! Tài khoản đã được tạo thành công.";

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToHomeByRole();
        }

        return View(new LoginVm { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginVm model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _authService.ValidateLoginAsync(model.Email, model.Password);
        if (!result.Success || result.Data is null)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }

        await SignInUserAsync(result.Data, model.RememberMe);
        TempData["SuccessMessage"] = $"Xin chào {result.Data.FullName}!";

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        if (result.Data.Role == UserRole.Admin)
        {
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        }

        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["SuccessMessage"] = "Bạn đã đăng xuất khỏi hệ thống.";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Profile()
    {
        var userId = GetCurrentUserId();
        var user = await _authService.GetUserByIdAsync(userId);
        if (user is null)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        var vm = new ProfileVm
        {
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            Address = user.Address,
            DriverLicenseNo = user.DriverLicenseNo
        };
        return View(vm);
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Profile(ProfileVm model)
    {
        var userId = GetCurrentUserId();
        var currentUser = await _authService.GetUserByIdAsync(userId);
        if (currentUser is null)
        {
            return RedirectToAction(nameof(Login));
        }

        model.Email = currentUser.Email;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _authService.UpdateProfileAsync(userId, model);
        if (!result.Success)
        {
            if (result.ErrorCode == "DUPLICATE_PHONE")
            {
                ModelState.AddModelError(nameof(model.PhoneNumber), result.Message);
            }
            else
            {
                ModelState.AddModelError(string.Empty, result.Message);
            }
            return View(model);
        }

        // Làm mới Cookie để cập nhật tên hiển thị trên thanh điều hướng
        var updatedUser = await _authService.GetUserByIdAsync(userId);
        if (updatedUser is not null)
        {
            await SignInUserAsync(updatedUser, isPersistent: false);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordVm model)
    {
        var userId = GetCurrentUserId();
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = string.Join(" ", ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Profile));
        }

        var result = await _authService.ChangePasswordAsync(userId, model);
        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Profile));
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Profile));
    }

    private async Task SignInUserAsync(User user, bool isPersistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = isPersistent });
    }

    private int GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out var id) ? id : 0;
    }

    private IActionResult RedirectToHomeByRole()
    {
        if (User.IsInRole(nameof(UserRole.Admin)))
        {
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        }
        return RedirectToAction("Index", "Home");
    }
}
