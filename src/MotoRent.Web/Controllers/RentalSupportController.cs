using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Services.Implementations;

namespace MotoRent.Web.Controllers;

[Authorize, AutoValidateAntiforgeryToken]
public class RentalSupportController(MotoRentDbContext db, RentalSupportService support) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private IActionResult Finish(int id, string? error, bool admin = false) {
        TempData[error == null ? "SuccessMessage" : "ErrorMessage"] = error ?? "Đã ghi nhận.";
        return RedirectToAction("Details", admin ? "Orders" : "MyOrders", new { area = admin ? "Admin" : "", id });
    }
    [HttpPost, Authorize(Roles = "Customer")]
    public async Task<IActionResult> Extend(int id, DateTime due) => Finish(id, await support.Request(id, Actor, due));
    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Review(int id, int requestId, bool approve) => Finish(id, await support.Review(id, requestId, Actor, approve), true);
    [HttpPost, Authorize(Roles = "Customer")]
    public async Task<IActionResult> OnTime(int id) => Finish(id, await support.Change(id, Actor, async order => {
        var reminder = await db.RentalReminders.SingleOrDefaultAsync(r => r.RentalOrderId == id && r.DueAt == order.ReturnExpectedAt);
        if (reminder == null) return "Không có lời nhắc cho hạn trả hiện tại.";
        reminder.Acknowledged = true;
        return null;
    }));
    [HttpGet, Authorize(Roles = "Customer"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Notices() => ViewComponent("RentalNotices");
    public record Position(double? Latitude, double? Longitude, double? Accuracy);
    [HttpPost, Authorize(Roles = "Customer")]
    public async Task<IActionResult> Location(int id, [FromBody] Position? point) {
        if (point?.Latitude is not double lat || point.Longitude is not double lon || point.Accuracy is not double accuracy || !double.IsFinite(lat) || !double.IsFinite(lon) || !double.IsFinite(accuracy) || Math.Abs(lat)>90 || Math.Abs(lon)>180 || accuracy<0) return BadRequest();
        var error = await support.Change(id, Actor, async order => {
            var location = await db.SharedRentalLocations.SingleOrDefaultAsync(item => item.RentalOrderId == id);
            if (location == null) { location = new() { RentalOrderId = id }; db.Add(location); }
            location.Latitude = lat; location.Longitude = lon; location.Accuracy = accuracy; location.SharedAt = VietnamTime.Now;
            return null;
        });
        return error == null ? NoContent() : NotFound();
    }
}
