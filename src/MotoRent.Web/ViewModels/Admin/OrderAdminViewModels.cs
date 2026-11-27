using System.ComponentModel.DataAnnotations;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;

namespace MotoRent.Web.ViewModels.Admin;

/// <summary>
/// Tổng hợp 5 chỉ tiêu tài chính và sổ giao dịch của một đơn thuê (BR-10..12).
/// </summary>
public class OrderFinancialSummaryVm
{
    public int OrderId { get; set; }
    public decimal RentalFeeCollected { get; set; }
    public decimal SurchargeCollected { get; set; }
    public decimal DepositCollected { get; set; }
    public decimal DepositRefunded { get; set; }
    public decimal RevenueRefunded { get; set; }
    public decimal DepositOffsetAmount { get; set; }
    public decimal DepositHeld { get; set; }
    public decimal NetRevenue { get; set; }
    public IReadOnlyList<Payment> Payments { get; set; } = Array.Empty<Payment>();
}

/// <summary>
/// Kết quả xem trước quyết toán phí trả trễ và cấn trừ tiền cọc (docs/08 Mục 2.3).
/// </summary>
public class SettlementPreviewVm
{
    public bool IsValid { get; set; } = true;
    public string? ErrorCode { get; set; }
    public string? Message { get; set; }
    public int OrderId { get; set; }
    public int LateMinutes { get; set; }
    public int GraceMinutes { get; set; }
    public int LateDays { get; set; }
    public decimal SuggestedLateFee { get; set; }
    public decimal ExpectedRentalAmount { get; set; }
    public decimal AlreadyPaidRental { get; set; }
    public decimal DepositCollected { get; set; }
    public decimal TotalPayableNow { get; set; }
    public decimal DepositOffsetAmount { get; set; }
    public decimal CashRefundToCustomer { get; set; }
    public decimal AdditionalCashFromCustomer { get; set; }
    public decimal ProjectedNetRevenue { get; set; }
    public decimal ProjectedDepositHeldAfterSettle { get; set; }
}

/// <summary>
/// Biểu mẫu ghi nhận bổ sung một giao dịch thu/chi lẻ tại quầy.
/// </summary>
public class CreatePaymentVm
{
    [Required]
    public PaymentType PaymentType { get; set; } = PaymentType.RentalFee;

    public SurchargeCategory? SurchargeCategory { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập số tiền giao dịch.")]
    [Range(1, 1_000_000_000, ErrorMessage = "Số tiền giao dịch phải lớn hơn 0.")]
    public decimal Amount { get; set; }

    [Required]
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    public string? Note { get; set; }
}

/// <summary>
/// Biểu mẫu lập biên bản giao xe và thu tiền đặt cọc tại quầy (TC-21).
/// </summary>
public class HandoverPickupVm
{
    public DateTime HandoverAt { get; set; } = VietnamTime.Now;

    [Range(0, 999_999, ErrorMessage = "Số công-tơ-mét không hợp lệ.")]
    public int? OdometerKm { get; set; }

    [MaxLength(50, ErrorMessage = "Mức nhiên liệu tối đa 50 ký tự.")]
    public string? FuelLevel { get; set; } = "Đầy bình (100%)";

    [Required(ErrorMessage = "Vui lòng ghi nhận tình trạng thực tế của xe khi bàn giao.")]
    [MaxLength(500, ErrorMessage = "Tình trạng xe tối đa 500 ký tự.")]
    public string VehicleCondition { get; set; } = "Xe hoạt động tốt, đầy đủ 02 mũ bảo hiểm chuẩn + áo mưa, đã đối chiếu CCCD gắn chip & GPLX bản gốc.";

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    public string? Note { get; set; }

    [Range(1, 1_000_000_000, ErrorMessage = "Số tiền cọc thu tại quầy phải lớn hơn 0.")]
    public decimal DepositCollected { get; set; }

    [Range(0, 1_000_000_000, ErrorMessage = "Tiền thuê thu trước không được âm.")]
    public decimal PrepaidRentalAmount { get; set; }

    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;
}

/// <summary>
/// Biểu mẫu nhận trả xe, cấn trừ tiền cọc và chốt quyết toán hoàn tất đơn (TC-22, TC-23).
/// </summary>
public class HandoverReturnVm
{
    [Required(ErrorMessage = "Vui lòng nhập thời điểm trả xe thực tế.")]
    public DateTime ReturnActualAt { get; set; } = VietnamTime.Now;

    [Range(0, 999_999, ErrorMessage = "Số công-tơ-mét không hợp lệ.")]
    public int? OdometerKm { get; set; }

    [MaxLength(50, ErrorMessage = "Mức nhiên liệu tối đa 50 ký tự.")]
    public string? FuelLevel { get; set; } = "Tương đương lúc nhận";

    [Required(ErrorMessage = "Vui lòng ghi nhận tình trạng xe khi nhận trả.")]
    [MaxLength(500, ErrorMessage = "Tình trạng xe tối đa 500 ký tự.")]
    public string VehicleCondition { get; set; } = "Xe nguyên vẹn, hoạt động bình thường, đủ phụ kiện.";

    [MaxLength(500, ErrorMessage = "Ghi chú biên bản tối đa 500 ký tự.")]
    public string? Note { get; set; }

    [Range(0, 1_000_000_000, ErrorMessage = "Phí trả trễ không được âm.")]
    public decimal FinalLateFee { get; set; }

    [MaxLength(500, ErrorMessage = "Lý do điều chỉnh phí trễ tối đa 500 ký tự.")]
    public string? AdjustmentNote { get; set; }

    [Range(0, 1_000_000_000, ErrorMessage = "Phí hư hỏng / phụ phí khác không được âm.")]
    public decimal DamageOrOtherFee { get; set; }

    [MaxLength(500, ErrorMessage = "Mô tả phụ phí hư hỏng tối đa 500 ký tự.")]
    public string? DamageNote { get; set; }

    public bool UseDepositOffset { get; set; } = true;

    public PaymentMethod CashPaymentMethod { get; set; } = PaymentMethod.Cash;

    public bool ConfirmIrreversible { get; set; }
}

/// <summary>
/// Bộ lọc tìm kiếm danh sách đơn thuê cho Quản trị viên (A04).
/// </summary>
public class AdminOrderFilterVm
{
    public RentalOrderStatus? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int? VehicleId { get; set; }
    public string? Keyword { get; set; }
    public bool OnlyNoShowOverdue { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
}

public class AdminOrderVehicleOptionVm
{
    public int Id { get; set; }
    public string Label { get; set; } = string.Empty;
}

public class AdminOrderListItemVm
{
    public int Id { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public int CustomerLateCancelOrNoShowCount { get; set; }
    public int VehicleId { get; set; }
    public string VehicleName { get; set; } = string.Empty;
    public string LicensePlate { get; set; } = string.Empty;
    public DateTime PickupExpectedAt { get; set; }
    public DateTime ReturnExpectedAt { get; set; }
    public int RentalDays { get; set; }
    public decimal ExpectedRentalAmount { get; set; }
    public decimal RequiredDeposit { get; set; }
    public RentalOrderStatus Status { get; set; }
    public CancelSubType CancelSubType { get; set; }
    public bool HasPendingCancelRequest { get; set; }
    public bool IsNoShowOverdue { get; set; }
    public bool IsReturnOverdue { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AdminOrderListResultVm
{
    public AdminOrderFilterVm Filter { get; set; } = new();
    public IReadOnlyList<AdminOrderListItemVm> Items { get; set; } = Array.Empty<AdminOrderListItemVm>();
    public IReadOnlyList<AdminOrderListItemVm> OverdueNoShowOrders { get; set; } = Array.Empty<AdminOrderListItemVm>();
    public IReadOnlyList<AdminOrderVehicleOptionVm> Vehicles { get; set; } = Array.Empty<AdminOrderVehicleOptionVm>();
    public int TotalItems { get; set; }
    public int TotalPages { get; set; }
    public int PendingCount { get; set; }
    public int ConfirmedCount { get; set; }
    public int InProgressCount { get; set; }
    public int CompletedCount { get; set; }
    public int CancelledOrRejectedCount { get; set; }
    public int PendingCancelRequestCount { get; set; }
    public int AutoExpiredCount { get; set; }
}

/// <summary>
/// ViewModel toàn diện cho màn hình Tác nghiệp & Quyết toán Đơn thuê (A05).
/// </summary>
public class AdminOrderDetailVm
{
    public RentalOrder Order { get; set; } = null!;
    public OrderFinancialSummaryVm FinancialSummary { get; set; } = new();
    public CancelRequest? PendingCancelRequest { get; set; }
    public IReadOnlyList<CancelRequest> CancelRequests { get; set; } = Array.Empty<CancelRequest>();
    public HandoverRecord? PickupHandover { get; set; }
    public HandoverRecord? ReturnHandover { get; set; }
    public IReadOnlyList<OrderStatusHistory> StatusHistories { get; set; } = Array.Empty<OrderStatusHistory>();

    public bool IsNoShowOverdue { get; set; }
    public int NoShowGraceHours { get; set; }

    public HandoverPickupVm PickupForm { get; set; } = new();
    public HandoverReturnVm ReturnForm { get; set; } = new();
    public SettlementPreviewVm InitialSettlementPreview { get; set; } = new();
    public CreatePaymentVm AddPaymentForm { get; set; } = new();
}
