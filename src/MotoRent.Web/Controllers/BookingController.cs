using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Booking;

namespace MotoRent.Web.Controllers;

public class BookingController : Controller
{
    private readonly IBookingService _bookingService;

    public BookingController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    /// <summary>
    /// Internal AJAX JSON API kiểm tra lịch xe trống và tính giá dự kiến theo phút nguyên (docs/08 Mục 2.1).
    /// </summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> CheckAvailability(int vehicleId, DateTime pickupAt, DateTime returnAt)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new AvailabilityCheckResultVm
            {
                IsValidInput = false,
                IsAvailable = false,
                ErrorCode = "INVALID_TIME_RANGE",
                Message = "Định dạng ngày giờ nhận hoặc trả xe không hợp lệ."
            });
        }

        var res = await _bookingService.CheckAvailabilityAsync(vehicleId, pickupAt, returnAt);
        if (!res.IsValidInput)
        {
            return BadRequest(res);
        }

        return Ok(res);
    }

    [Authorize(Roles = nameof(UserRole.Customer))]
    [HttpGet]
    public async Task<IActionResult> Create(int vehicleId, DateTime? pickupAt = null, DateTime? returnAt = null)
    {
        if (vehicleId <= 0)
        {
            return RedirectToAction("Index", "Vehicles");
        }

        var vm = await _bookingService.PrepareCreateBookingVmAsync(
            vehicleId,
            GetCurrentUserId(),
            pickupAt,
            returnAt);

        if (vm is null)
        {
            return NotFound();
        }

        return View(vm);
    }

    [Authorize(Roles = nameof(UserRole.Customer))]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateBookingVm model)
    {
        var userId = GetCurrentUserId();

        if (!ModelState.IsValid)
        {
            await _bookingService.PopulateCreateBookingDisplayAsync(model, userId);
            return View(model);
        }

        var result = await _bookingService.CreateOrderAsync(userId, model);
        if (!result.Success || result.Data is null)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await _bookingService.PopulateCreateBookingDisplayAsync(model, userId);
            return View(model);
        }

        TempData["BookingJustCreated"] = true;
        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction("Details", "MyOrders", new { id = result.Data.Id });
    }

    private int GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out var id) ? id : 0;
    }
}
