using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Data;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;

namespace MotoRent.Web.ViewComponents;

public record SupportPanel(RentalOrder Order, RentalExtensionRequest? Request, RentalReminder? Reminder, SharedRentalLocation? Location, bool Admin);
public class RentalSupportViewComponent(MotoRentDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(int id) {
        var admin = User.IsInRole("Admin");
        if (!int.TryParse(HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return Content("");
        var order = await db.RentalOrders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id && o.Status == RentalOrderStatus.InProgress && (admin || o.UserId == actor));
        if (order == null) return Content("");
        var request = await db.RentalExtensionRequests.AsNoTracking().Where(r => r.RentalOrderId == id).OrderByDescending(r => r.Id).FirstOrDefaultAsync();
        var reminder = await db.RentalReminders.AsNoTracking().SingleOrDefaultAsync(r => r.RentalOrderId == id && r.DueAt == order.ReturnExpectedAt);
        var location = admin ? await db.SharedRentalLocations.AsNoTracking().SingleOrDefaultAsync(r => r.RentalOrderId == id) : null;
        return View(new SupportPanel(order, request, reminder, location, admin));
    }
}
