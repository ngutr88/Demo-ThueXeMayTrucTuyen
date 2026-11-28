using MotoRent.Web.ViewModels.Admin;

namespace MotoRent.Web.Services.Interfaces;

/// <summary>
/// Dịch vụ tổng hợp KPI Bảng điều khiển Quản trị (A01) và Báo cáo Thực thu & Đối soát Tiền cọc (A06 - FR-29).
/// </summary>
public interface IReportService
{
    Task<AdminDashboardVm> GetDashboardSummaryAsync();
    Task<AdminDashboardVm> GetDashboardSummaryAsync(DateTime? asOfNow);
    Task<int> CountAvailableVehiclesRightNowAsync(DateTime? asOfNow = null);
    Task<IReadOnlyList<DashboardPendingOrderVm>> GetPendingOrdersWithConflictsAsync(int take = 8, DateTime? asOfNow = null);
    Task<(IReadOnlyList<DashboardScheduleItemVm> Pickups, int TotalPickups, IReadOnlyList<DashboardScheduleItemVm> Returns, int TotalReturns)> GetTodayTomorrowScheduleAsync(int take = 5, DateTime? asOfNow = null);
    Task<RevenueReportResultVm> GetRevenueReportAsync(RevenueReportFilterVm? filter = null);
}
