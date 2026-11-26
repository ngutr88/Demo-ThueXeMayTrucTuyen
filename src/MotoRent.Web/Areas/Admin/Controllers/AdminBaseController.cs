using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotoRent.Web.Models.Enums;

namespace MotoRent.Web.Areas.Admin.Controllers;

/// <summary>
/// Lớp cơ sở bắt buộc kiểm tra vai trò Admin ở tầng Server cho toàn bộ khu vực Quản trị (NFR-01).
/// </summary>
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public abstract class AdminBaseController : Controller
{
    protected int CurrentAdminId
    {
        get
        {
            var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(raw, out var id) ? id : 0;
        }
    }
}
