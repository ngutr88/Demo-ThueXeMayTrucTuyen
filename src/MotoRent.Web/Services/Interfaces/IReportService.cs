using MotoRent.Web.ViewModels.Admin;

namespace MotoRent.Web.Services.Interfaces;

/// <summary>
/// Dịch vụ tổng hợp KPI Bảng điều khiển Quản trị (A01) và Báo cáo Thực thu & Đối soát Tiền cọc (A06 - FR-29).
/// </summary>
public interface IReportService
{
    Task<AdminDashboardVm> GetDashboardSummaryAsync();
    Task<RevenueReportResultVm> GetRevenueReportAsync(RevenueReportFilterVm? filter = null);
}
