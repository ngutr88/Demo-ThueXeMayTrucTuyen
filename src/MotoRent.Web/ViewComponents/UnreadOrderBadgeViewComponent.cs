using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Data;

namespace MotoRent.Web.ViewComponents;

public class UnreadOrderBadgeViewComponent : ViewComponent
{
    private readonly MotoRentDbContext _db;

    public UnreadOrderBadgeViewComponent(MotoRentDbContext db)
    {
        _db = db;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (UserClaimsPrincipal.Identity?.IsAuthenticated != true)
        {
            return Content(string.Empty);
        }

        var rawId = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(rawId, out var userId))
        {
            return Content(string.Empty);
        }

        var unreadCount = await _db.RentalOrders
            .AsNoTracking()
            .CountAsync(o => o.UserId == userId && o.HasUnreadCustomerUpdate);

        return View(unreadCount);
    }
}
