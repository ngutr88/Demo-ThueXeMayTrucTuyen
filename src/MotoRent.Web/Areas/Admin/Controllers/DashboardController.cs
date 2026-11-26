using Microsoft.AspNetCore.Mvc;
using MotoRent.Web.Services.Interfaces;

namespace MotoRent.Web.Areas.Admin.Controllers;

/// <summary>
/// Bảng điều khiển Quản trị cửa hàng (A01) - Tổng hợp KPI thực thu, tiền cọc giữ hộ, cảnh báo No-show & trả xe trễ.
/// </summary>
public class DashboardController : AdminBaseController
{
    private readonly IReportService _reportService;

    public DashboardController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var model = await _reportService.GetDashboardSummaryAsync();

        ViewBag.TotalVehicles = model.TotalActiveVehiclesCount;
        ViewBag.AvailableVehicles = model.AvailableVehiclesCount;
        ViewBag.PendingOrders = model.PendingOrdersCount;
        ViewBag.OverdueNoShowCount = model.OverdueNoShowCount;
        ViewBag.MonthlyNetRevenue = model.MonthlyNetRevenue;
        ViewBag.DepositHeld = model.TotalDepositHeld;
        ViewBag.CurrentMonthLabel = model.CurrentMonthLabel;

        return View(model);
    }
}
