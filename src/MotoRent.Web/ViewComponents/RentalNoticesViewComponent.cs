using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Data;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;

namespace MotoRent.Web.ViewComponents;

public record SupportNotice(int Id, string Code, DateTime Due);
public class RentalNoticesViewComponent(MotoRentDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() {
        if (User.IsInRole("Admin")) return View(await db.RentalExtensionRequests.AsNoTracking().Where(req => req.State == ExtensionState.Pending && req.RentalOrder.Status == RentalOrderStatus.InProgress).OrderBy(req => req.RequestedAt).Select(req => new SupportNotice(req.RentalOrderId, req.RentalOrder.OrderCode, req.ProposedDue)).ToListAsync());
        if (!User.IsInRole("Customer") || !int.TryParse(HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var owner)) return Content("");
        return View(await db.RentalReminders.AsNoTracking().Where(r => !r.Acknowledged && r.RentalOrder.UserId == owner && r.RentalOrder.Status == RentalOrderStatus.InProgress && r.DueAt == r.RentalOrder.ReturnExpectedAt).OrderBy(r => r.DueAt).Select(r => new SupportNotice(r.RentalOrderId, r.RentalOrder.OrderCode, r.DueAt)).ToListAsync());
    }
}
