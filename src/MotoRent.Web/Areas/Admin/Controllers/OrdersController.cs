using Microsoft.AspNetCore.Mvc;
using MotoRent.Web.Helpers;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Admin;

namespace MotoRent.Web.Areas.Admin.Controllers;

public class OrdersController : AdminBaseController
{
    private readonly IBookingService _bookingService;
    private readonly IPaymentService _paymentService;

    public OrdersController(IBookingService bookingService, IPaymentService paymentService)
    {
        _bookingService = bookingService;
        _paymentService = paymentService;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] AdminOrderFilterVm filter)
    {
        var vm = await _bookingService.GetAdminOrdersAsync(filter);
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var vm = await _bookingService.GetAdminOrderDetailAsync(id);
        if (vm is null)
        {
            return NotFound();
        }

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(int id)
    {
        var res = await _bookingService.ConfirmOrderAsync(id, CurrentAdminId);
        if (res.Success)
        {
            TempData["SuccessMessage"] = res.Message;
        }
        else
        {
            TempData["ErrorMessage"] = res.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string reason)
    {
        var res = await _bookingService.RejectOrderAsync(id, CurrentAdminId, reason);
        if (res.Success)
        {
            TempData["SuccessMessage"] = res.Message;
        }
        else
        {
            TempData["ErrorMessage"] = res.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProcessCancel(int id, bool approve, string? adminNote)
    {
        var res = await _bookingService.ProcessCancelRequestAsync(id, CurrentAdminId, approve, adminNote);
        if (res.Success)
        {
            TempData["SuccessMessage"] = res.Message;
        }
        else
        {
            TempData["ErrorMessage"] = res.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AdminCancel(int id, string reason)
    {
        var res = await _bookingService.AdminCancelOrderAsync(id, CurrentAdminId, reason);
        if (res.Success)
        {
            TempData["SuccessMessage"] = res.Message;
        }
        else
        {
            TempData["ErrorMessage"] = res.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkNoShow(int id, string? returnUrl = null)
    {
        var res = await _bookingService.MarkNoShowAsync(id, CurrentAdminId);
        if (res.Success)
        {
            TempData["SuccessMessage"] = res.Message;
        }
        else
        {
            TempData["ErrorMessage"] = res.Message;
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pickup(int id, HandoverPickupVm model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = GetFirstModelStateError();
            return RedirectToAction(nameof(Details), new { id });
        }

        var res = await _bookingService.RecordPickupAsync(id, CurrentAdminId, model);
        if (res.Success)
        {
            TempData["SuccessMessage"] = res.Message;
        }
        else
        {
            TempData["ErrorMessage"] = res.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>
    /// Internal AJAX JSON API xem trước quyết toán phí trả trễ và cấn trừ tiền cọc (docs/08 Mục 2.3).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> PreviewSettlement(
        int orderId,
        DateTime? returnActualAt = null,
        decimal damageOrOtherFee = 0m,
        bool useDepositOffset = true)
    {
        if (orderId <= 0)
        {
            return BadRequest(new { message = "Mã đơn thuê không hợp lệ." });
        }

        var actualReturn = returnActualAt.HasValue
            ? DateTime.SpecifyKind(returnActualAt.Value, DateTimeKind.Unspecified)
            : VietnamTime.Now;

        var preview = await _paymentService.PreviewSettlementAsync(
            orderId,
            actualReturn,
            damageOrOtherFee,
            useDepositOffset);

        if (preview.OrderId == 0)
        {
            return NotFound(new { message = "Không tìm thấy thông tin đơn thuê." });
        }

        if (!preview.IsValid)
        {
            return BadRequest(preview);
        }

        return Ok(preview);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReturnAndSettle(int id, HandoverReturnVm model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = GetFirstModelStateError();
            return RedirectToAction(nameof(Details), new { id });
        }

        var res = await _bookingService.RecordReturnAndSettleAsync(id, CurrentAdminId, model);
        if (res.Success)
        {
            TempData["SuccessMessage"] = res.Message;
        }
        else
        {
            TempData["ErrorMessage"] = res.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddPayment(int id, CreatePaymentVm model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = GetFirstModelStateError();
            return RedirectToAction(nameof(Details), new { id });
        }

        var res = await _paymentService.AddPaymentAsync(id, CurrentAdminId, model);
        if (res.Success)
        {
            TempData["SuccessMessage"] = res.Message;
        }
        else
        {
            TempData["ErrorMessage"] = res.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    private string GetFirstModelStateError() =>
        ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Dữ liệu biểu mẫu không hợp lệ." : e.ErrorMessage)
            .FirstOrDefault() ?? "Dữ liệu biểu mẫu không hợp lệ.";
}
