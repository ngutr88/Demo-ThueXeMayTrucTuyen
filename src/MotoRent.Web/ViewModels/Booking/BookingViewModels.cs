using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.ViewModels.Admin;

namespace MotoRent.Web.ViewModels.Booking;

public static class EnumDisplayExtensions
{
    public static string ToVietnameseLabel<TEnum>(this TEnum value) where TEnum : struct, Enum
    {
        var member = typeof(TEnum).GetMember(value.ToString()).FirstOrDefault();
        var display = member?.GetCustomAttributes(typeof(DisplayAttribute), false)
            .OfType<DisplayAttribute>()
            .FirstOrDefault();
        return display?.Name ?? value.ToString();
    }
}

public class ConflictWindowVm
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
}

/// <summary>
/// Kết quả kiểm tra lịch xe trống và tạm tính giá thuê theo phút nguyên (docs/08 Mục 2.1).
/// </summary>
public class AvailabilityCheckResultVm
{
    public bool IsValidInput { get; set; }
    public bool IsAvailable { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ErrorCode { get; set; }

    public string Message { get; set; } = string.Empty;
    public int TotalMinutes { get; set; }
    public int RentalDays { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal ExpectedRentalAmount { get; set; }
    public decimal RequiredDeposit { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ConflictWindowVm? ConflictWindow { get; set; }
}

/// <summary>
/// Biểu mẫu đặt thuê xe phía khách hàng (M05).
/// </summary>
public class CreateBookingVm
{
    [Required]
    public int VehicleId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn thời điểm nhận xe dự kiến.")]
    [Display(Name = "Thời điểm nhận xe dự kiến")]
    public DateTime PickupAt { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn thời điểm trả xe dự kiến.")]
    [Display(Name = "Thời điểm trả xe dự kiến")]
    public DateTime ReturnAt { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    [Display(Name = "Ghi chú cho cửa hàng (tùy chọn)")]
    public string? CustomerNote { get; set; }

    // Thông tin hiển thị tóm tắt xe & khách hàng trên màn hình M05 (chỉ hiển thị, không bắt buộc post lên)
    [ValidateNever]
    public string VehicleName { get; set; } = string.Empty;

    [ValidateNever]
    public string VehicleTypeName { get; set; } = string.Empty;

    [ValidateNever]
    public string DisplayLicensePlate { get; set; } = string.Empty;

    [ValidateNever]
    public string? VehicleImageUrl { get; set; }

    [ValidateNever]
    public int ManufactureYear { get; set; }

    [ValidateNever]
    public string Color { get; set; } = string.Empty;

    [ValidateNever]
    public decimal DailyPrice { get; set; }

    [ValidateNever]
    public decimal DepositAmount { get; set; }

    [ValidateNever]
    public int EstimatedDays { get; set; }

    [ValidateNever]
    public decimal EstimatedRentalAmount { get; set; }

    [ValidateNever]
    public bool IsInitiallyAvailable { get; set; } = true;

    [ValidateNever]
    public string? InitialAvailabilityMessage { get; set; }

    [ValidateNever]
    public string CustomerFullName { get; set; } = string.Empty;

    [ValidateNever]
    public string CustomerPhone { get; set; } = string.Empty;

    [ValidateNever]
    public string CustomerEmail { get; set; } = string.Empty;

    [ValidateNever]
    public string? CustomerDriverLicenseNo { get; set; }
}

/// <summary>
/// Dòng đơn thuê trong danh sách Đơn của tôi (M06).
/// </summary>
public class MyOrderItemVm
{
    public int Id { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public int VehicleId { get; set; }
    public string VehicleName { get; set; } = string.Empty;
    public string VehicleTypeName { get; set; } = string.Empty;
    public string? VehicleImageUrl { get; set; }
    public string DisplayLicensePlate { get; set; } = string.Empty;
    public bool IsPlateMasked { get; set; }
    public DateTime PickupExpectedAt { get; set; }
    public DateTime ReturnExpectedAt { get; set; }
    public int RentalDays { get; set; }
    public decimal UnitPriceSnapshot { get; set; }
    public decimal ExpectedRentalAmount { get; set; }
    public decimal RequiredDeposit { get; set; }
    public RentalOrderStatus Status { get; set; }
    public CancelSubType CancelSubType { get; set; }
    public bool HasUnreadCustomerUpdate { get; set; }
    public bool HasPendingCancelRequest { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// ViewModel trang Danh sách Đơn của tôi (M06).
/// </summary>
public class MyOrderListVm
{
    public RentalOrderStatus? CurrentStatusFilter { get; set; }
    public int TotalCount { get; set; }
    public int PendingCount { get; set; }
    public int ConfirmedCount { get; set; }
    public int InProgressCount { get; set; }
    public int CompletedCount { get; set; }
    public int CancelledOrRejectedCount { get; set; }
    public IReadOnlyList<MyOrderItemVm> Items { get; set; } = Array.Empty<MyOrderItemVm>();
}

/// <summary>
/// ViewModel trang Chi tiết đơn thuê phía khách hàng (M07).
/// </summary>
public class MyOrderDetailVm
{
    public int Id { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public int VehicleId { get; set; }
    public string VehicleName { get; set; } = string.Empty;
    public string VehicleTypeName { get; set; } = string.Empty;
    public string? VehicleImageUrl { get; set; }
    public string VehicleColor { get; set; } = string.Empty;
    public int ManufactureYear { get; set; }
    public string DisplayLicensePlate { get; set; } = string.Empty;
    public bool IsPlateMasked { get; set; }

    public DateTime PickupExpectedAt { get; set; }
    public DateTime ReturnExpectedAt { get; set; }
    public DateTime? PickupActualAt { get; set; }
    public DateTime? ReturnActualAt { get; set; }

    public int RentalDays { get; set; }
    public decimal UnitPriceSnapshot { get; set; }
    public decimal ExpectedRentalAmount { get; set; }
    public decimal RequiredDeposit { get; set; }

    public RentalOrderStatus Status { get; set; }
    public CancelSubType CancelSubType { get; set; }
    public string? CustomerNote { get; set; }
    public string? RejectOrCancelReason { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool BookingJustCreated { get; set; }
    public bool IsWithin24HoursBeforePickup { get; set; }

    public CancelRequest? LatestCancelRequest { get; set; }
    public HandoverRecord? PickupHandover { get; set; }
    public HandoverRecord? ReturnHandover { get; set; }
    public OrderFinancialSummaryVm FinancialSummary { get; set; } = new();
    public IReadOnlyList<OrderStatusHistory> StatusHistories { get; set; } = Array.Empty<OrderStatusHistory>();
}
