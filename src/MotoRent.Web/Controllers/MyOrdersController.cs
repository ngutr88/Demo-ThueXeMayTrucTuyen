using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Services.Interfaces;

namespace MotoRent.Web.Controllers;

[Authorize(Roles = nameof(UserRole.Customer))]
public class MyOrdersController : Controller
{
    private readonly IBookingService _bookingService;

    public MyOrdersController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(RentalOrderStatus? status = null)
    {
        await _bookingService.ExpireOverduePendingOrdersAsync();
        var vm = await _bookingService.GetCustomerOrdersAsync(GetCurrentUserId(), status);
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        await _bookingService.ExpireOverduePendingOrdersAsync();

        bool bookingJustCreated = TempData["BookingJustCreated"] is true;
        var res = await _bookingService.GetCustomerOrderDetailAsync(id, GetCurrentUserId(), bookingJustCreated);

        if (!res.Success)
        {
            if (res.ErrorCode == "FORBIDDEN")
            {
                return Forbid();
            }

            return NotFound();
        }

        return View(res.Data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SelfCancel(int id, string? returnUrl = null)
    {
        var res = await _bookingService.SelfCancelPendingAsync(id, GetCurrentUserId());
        if (!res.Success)
        {
            if (res.ErrorCode == "FORBIDDEN")
            {
                return Forbid();
            }

            if (res.ErrorCode == "NOT_FOUND")
            {
                return NotFound();
            }

            TempData["ErrorMessage"] = res.Message;
        }
        else
        {
            TempData["SuccessMessage"] = res.Message;
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestCancel(int id, string reason)
    {
        var res = await _bookingService.SubmitCancelRequestAsync(id, GetCurrentUserId(), reason);
        if (!res.Success)
        {
            if (res.ErrorCode == "FORBIDDEN")
            {
                return Forbid();
            }

            if (res.ErrorCode == "NOT_FOUND")
            {
                return NotFound();
            }

            TempData["ErrorMessage"] = res.Message;
        }
        else
        {
            TempData["SuccessMessage"] = res.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    private int GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out var id) ? id : 0;
    }
}
