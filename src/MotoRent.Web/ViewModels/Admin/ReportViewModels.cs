namespace MotoRent.Web.ViewModels.Admin;

/// <summary>
/// ViewModel tổng hợp cho màn hình Bảng điều khiển Quản trị (A01).
/// </summary>
public class AdminDashboardVm
{
    public string CurrentMonthLabel { get; set; } = string.Empty;
    public DateTime GeneratedAt { get; set; }

    // --- 4 KPI chính & Trạng thái đội xe (BR-11, BR-12) ---
    public decimal MonthlyRentalFee { get; set; }
    public decimal MonthlySurcharge { get; set; }
    public decimal MonthlyRevenueRefund { get; set; }
    public decimal MonthlyNetRevenue { get; set; }
    public decimal TotalDepositHeld { get; set; }

    public int PendingOrdersCount { get; set; }
    public int ConfirmedOrdersCount { get; set; }
    public int InProgressOrdersCount { get; set; }
    public int CompletedOrdersCount { get; set; }
    public int PendingCancelRequestsCount { get; set; }

    public int AvailableVehiclesCount { get; set; }
    public int AvailableRightNowVehiclesCount { get; set; }
    public int BusyRightNowVehiclesCount { get; set; }
    public int TotalActiveVehiclesCount { get; set; }
    public int MaintenanceVehiclesCount { get; set; }
    public int RetiredVehiclesCount { get; set; }

    /// <summary>
    /// Tổng số đơn cần xử lý ngay (gộp Quá hạn nhận, Quá hạn trả, Yêu cầu hủy, Chờ duyệt) không đếm trùng đơn xuất hiện ở 2 bảng.
    /// </summary>
    public int UrgentActionTotalCount { get; set; }

    /// <summary>
    /// Tab mặc định mở trong khu "Cần xử lý ngay" theo thứ tự khẩn cấp có dữ liệu:
    /// overdue-pickup -> late-return -> cancel-requests -> pending-orders.
    /// </summary>
    public string DefaultUrgentTab { get; set; } = "overdue-pickup";

    // --- Việc hôm nay và ngày mai (B2) ---
    public IReadOnlyList<DashboardScheduleItemVm> UpcomingPickupsTodayTomorrow { get; set; }
        = Array.Empty<DashboardScheduleItemVm>();
    public int UpcomingPickupsTotalCount { get; set; }

    public IReadOnlyList<DashboardScheduleItemVm> UpcomingReturnsTodayTomorrow { get; set; }
        = Array.Empty<DashboardScheduleItemVm>();
    public int UpcomingReturnsTotalCount { get; set; }

    // --- Cảnh báo đỏ: Đơn Confirmed quá hạn nhận xe >= 2 giờ (nguy cơ khách không đến) ---
    public IReadOnlyList<DashboardOverduePickupVm> OverdueNoShowOrders { get; set; }
        = Array.Empty<DashboardOverduePickupVm>();

    public int OverdueNoShowCount => OverdueNoShowOrders.Count;

    // --- Cảnh báo cam: Đơn InProgress đã quá giờ hẹn trả xe (đang trả trễ) ---
    public IReadOnlyList<DashboardLateReturnVm> LateReturnOrders { get; set; }
        = Array.Empty<DashboardLateReturnVm>();

    public int LateReturnOrdersCount => LateReturnOrders.Count;

    // --- 8 đơn Pending có giờ nhận gần nhất đang chờ duyệt ---
    public IReadOnlyList<DashboardPendingOrderVm> RecentPendingOrders { get; set; }
        = Array.Empty<DashboardPendingOrderVm>();

    // --- Yêu cầu hủy đơn đang chờ xử lý ---
    public IReadOnlyList<DashboardCancelRequestVm> PendingCancelRequests { get; set; }
        = Array.Empty<DashboardCancelRequestVm>();
}

public class DashboardScheduleItemVm
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public DateTime ScheduledAt { get; set; }
    public bool IsToday { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string VehicleName { get; set; } = string.Empty;
    public string LicensePlate { get; set; } = string.Empty;
}

public class DashboardOverduePickupVm
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string VehicleName { get; set; } = string.Empty;
    public string LicensePlate { get; set; } = string.Empty;
    public DateTime PickupExpectedAt { get; set; }
    public DateTime ReturnExpectedAt { get; set; }
    public int OverdueMinutes { get; set; }
    public decimal OverdueHours { get; set; }
    public string OverdueDurationText { get; set; } = string.Empty;
    public bool HasPendingCancelRequest { get; set; }
    public int? PendingCancelRequestId { get; set; }
}

public class DashboardLateReturnVm
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string VehicleName { get; set; } = string.Empty;
    public string LicensePlate { get; set; } = string.Empty;
    public DateTime? PickupActualAt { get; set; }
    public DateTime ReturnExpectedAt { get; set; }
    public int LateMinutes { get; set; }
    public decimal OverdueHours { get; set; }
    public int BilledLateHours { get; set; }
    public int SuggestedLateDays { get; set; }
    public decimal SuggestedLateFee { get; set; }
    public string OverdueDurationText { get; set; } = string.Empty;
}

public class DashboardPendingOrderVm
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public int VehicleId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string VehicleName { get; set; } = string.Empty;
    public string LicensePlate { get; set; } = string.Empty;
    public DateTime PickupExpectedAt { get; set; }
    public DateTime ReturnExpectedAt { get; set; }
    public int RentalDays { get; set; }
    public decimal ExpectedRentalAmount { get; set; }
    public decimal RequiredDeposit { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsPickupPastDue { get; set; }
    public string WaitingDurationText { get; set; } = string.Empty;
    public string PickupRelativeText { get; set; } = string.Empty;
    public bool HasActiveScheduleConflict { get; set; }
    public IReadOnlyList<string> CompetingPendingShortCodes { get; set; } = Array.Empty<string>();
    public int TotalCompetingPendingCount { get; set; }
    public string CompetingPendingBadgeText { get; set; } = string.Empty;
}

public class DashboardCancelRequestVm
{
    public int CancelRequestId { get; set; }
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string VehicleName { get; set; } = string.Empty;
    public string LicensePlate { get; set; } = string.Empty;
    public DateTime PickupExpectedAt { get; set; }
    public DateTime ReturnExpectedAt { get; set; }
    public string Reason { get; set; } = string.Empty;
    public bool IsWithin24Hours { get; set; }
    public DateTime RequestedAt { get; set; }
}

/// <summary>
/// Bộ lọc truy vấn báo cáo thực thu & đối soát tiền cọc (A06 - FR-29).
/// </summary>
public class RevenueReportFilterVm
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    /// <summary>
    /// Nhóm dữ liệu theo "day" (dd/MM/yyyy) hoặc "month" (MM/yyyy).
    /// </summary>
    public string GroupBy { get; set; } = "day";
}

/// <summary>
/// Kết quả thống kê thực thu ròng tách bạch tiền cọc giữ hộ (A06 - FR-29, BR-11, BR-12, TC-24).
/// </summary>
public class RevenueReportResultVm
{
    public RevenueReportFilterVm Filter { get; set; } = new();
    public DateTime NormalizedFromDate { get; set; }
    public DateTime NormalizedToDate { get; set; }
    public string NormalizedGroupBy { get; set; } = "day";

    // --- Thống kê số lượng đơn theo trạng thái trong kỳ ---
    public int TotalOrdersCount { get; set; }
    public int PendingOrdersCount { get; set; }
    public int ConfirmedOrdersCount { get; set; }
    public int InProgressOrdersCount { get; set; }
    public int CompletedOrdersCount { get; set; }
    public int RejectedOrdersCount { get; set; }
    public int CancelledOrdersCount { get; set; }
    public int NoShowCancelledCount { get; set; }

    // --- Các chỉ tiêu dòng tiền phát sinh trong kỳ [FromDate, ToDate.AddDays(1)) ---
    public decimal TotalRentalFee { get; set; }
    public decimal TotalSurcharge { get; set; }
    public decimal TotalRevenueRefund { get; set; }

    /// <summary>
    /// Thực thu ròng = TotalRentalFee + TotalSurcharge - TotalRevenueRefund (BR-11).
    /// </summary>
    public decimal TotalNetRevenue { get; set; }

    // --- Tách theo phương thức thu đối với khoản doanh thu/phụ phí ---
    public decimal CashRevenueCollected { get; set; }
    public decimal BankTransferRevenueCollected { get; set; }

    // --- Đối soát tiền cọc giữ hộ trong kỳ & số dư toàn cửa hàng (BR-12) ---
    public decimal TotalDepositCollected { get; set; }
    public decimal TotalDepositRefunded { get; set; }
    public decimal TotalDepositOffset { get; set; }
    public decimal CurrentTotalDepositHeld { get; set; }

    // --- Bảng đối soát theo ngày/tháng kèm thanh tỷ trọng trực quan ---
    public IReadOnlyList<RevenuePeriodRowVm> PeriodRows { get; set; }
        = Array.Empty<RevenuePeriodRowVm>();

    // --- Top 5 xe đóng góp thực thu / số chuyến hoàn tất cao nhất trong kỳ ---
    public IReadOnlyList<TopVehicleRevenueVm> TopVehicles { get; set; }
        = Array.Empty<TopVehicleRevenueVm>();
}

public class RevenuePeriodRowVm
{
    public DateTime PeriodStart { get; set; }
    public string PeriodLabel { get; set; } = string.Empty;
    public int OrdersCount { get; set; }
    public int CompletedOrdersCount { get; set; }
    public decimal RentalFeeAmount { get; set; }
    public decimal SurchargeAmount { get; set; }
    public decimal RefundAmount { get; set; }
    public decimal NetRevenue { get; set; }
    public decimal DepositCollectedAmount { get; set; }
    public decimal DepositRefundedAmount { get; set; }
    public decimal RevenueSharePercent { get; set; }
}

public class TopVehicleRevenueVm
{
    public int VehicleId { get; set; }
    public string LicensePlate { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
    public string VehicleTypeName { get; set; } = string.Empty;
    public decimal DailyPrice { get; set; }
    public int CompletedTripsCount { get; set; }
    public int TotalOrdersCount { get; set; }
    public decimal RentalFeeAmount { get; set; }
    public decimal SurchargeAmount { get; set; }
    public decimal RefundAmount { get; set; }
    public decimal NetRevenue { get; set; }
    public decimal RevenueSharePercent { get; set; }
}
