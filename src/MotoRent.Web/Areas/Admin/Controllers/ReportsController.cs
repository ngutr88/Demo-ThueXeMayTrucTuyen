using Microsoft.AspNetCore.Mvc;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Admin;

namespace MotoRent.Web.Areas.Admin.Controllers;

/// <summary>
/// Quản lý màn hình Thống kê Thực thu & Đối soát Tiền cọc giữ hộ (A06 - FR-29, BR-11, BR-12).
/// </summary>
public class ReportsController : AdminBaseController
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] RevenueReportFilterVm? filter = null)
    {
        var model = await _reportService.GetRevenueReportAsync(filter);
        return View(model);
    }
}
