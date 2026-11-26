using System.ComponentModel.DataAnnotations;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Enums;

namespace MotoRent.Web.Models.Entities;

public class RentalOrder
{
    public int Id { get; set; }

    [Required, MaxLength(30)]
    public string OrderCode { get; set; } = string.Empty;

    public int UserId { get; set; }
    public User? User { get; set; }

    public int VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }

    public DateTime PickupExpectedAt { get; set; }

    public DateTime ReturnExpectedAt { get; set; }

    public int RentalDays { get; set; }

    public decimal UnitPriceSnapshot { get; set; }

    public decimal ExpectedRentalAmount { get; set; }

    public decimal RequiredDeposit { get; set; }

    public RentalOrderStatus Status { get; set; } = RentalOrderStatus.Pending;

    public CancelSubType CancelSubType { get; set; } = CancelSubType.None;

    public bool HasUnreadCustomerUpdate { get; set; }

    [MaxLength(500)]
    public string? CustomerNote { get; set; }

    [MaxLength(500)]
    public string? RejectOrCancelReason { get; set; }

    public DateTime? PickupActualAt { get; set; }

    public DateTime? ReturnActualAt { get; set; }

    public DateTime CreatedAt { get; set; } = VietnamTime.Now;

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<HandoverRecord> HandoverRecords { get; set; } = new List<HandoverRecord>();
    public ICollection<CancelRequest> CancelRequests { get; set; } = new List<CancelRequest>();
    public ICollection<OrderStatusHistory> StatusHistories { get; set; } = new List<OrderStatusHistory>();
}

public class Payment
{
    public int Id { get; set; }

    public int RentalOrderId { get; set; }
    public RentalOrder? RentalOrder { get; set; }

    public PaymentType PaymentType { get; set; }

    public SurchargeCategory? SurchargeCategory { get; set; }

    public decimal Amount { get; set; }

    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

    public DateTime PaidAt { get; set; } = VietnamTime.Now;

    [MaxLength(500)]
    public string? Note { get; set; }

    public int RecordedByAdminId { get; set; }
    public User? RecordedByAdmin { get; set; }
}

public class HandoverRecord
{
    public int Id { get; set; }

    public int RentalOrderId { get; set; }
    public RentalOrder? RentalOrder { get; set; }

    public HandoverType HandoverType { get; set; }

    public DateTime HandoverAt { get; set; } = VietnamTime.Now;

    public int? OdometerKm { get; set; }

    [MaxLength(50)]
    public string? FuelLevel { get; set; }

    [Required, MaxLength(500)]
    public string VehicleCondition { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Note { get; set; }

    public int AdminId { get; set; }
    public User? Admin { get; set; }
}

public class CancelRequest
{
    public int Id { get; set; }

    public int RentalOrderId { get; set; }
    public RentalOrder? RentalOrder { get; set; }

    [Required, MaxLength(500)]
    public string Reason { get; set; } = string.Empty;

    public CancelRequestStatus Status { get; set; } = CancelRequestStatus.Pending;

    public bool IsWithin24Hours { get; set; }

    public DateTime RequestedAt { get; set; } = VietnamTime.Now;

    public DateTime? ProcessedAt { get; set; }

    public int? ProcessedByAdminId { get; set; }
    public User? ProcessedByAdmin { get; set; }

    [MaxLength(500)]
    public string? AdminResponseNote { get; set; }
}

public class OrderStatusHistory
{
    public int Id { get; set; }

    public int RentalOrderId { get; set; }
    public RentalOrder? RentalOrder { get; set; }

    public RentalOrderStatus? OldStatus { get; set; }

    public RentalOrderStatus NewStatus { get; set; }

    public int? ChangedByUserId { get; set; }
    public User? ChangedByUser { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }

    public DateTime ChangedAt { get; set; } = VietnamTime.Now;
}

public class PolicyFaq
{
    public int Id { get; set; }

    [Required, MaxLength(80)]
    public string Category { get; set; } = string.Empty;

    [Required, MaxLength(300)]
    public string Question { get; set; } = string.Empty;

    [Required, MaxLength(1500)]
    public string Answer { get; set; } = string.Empty;

    [MaxLength(300)]
    public string? Keywords { get; set; }

    public int DisplayOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime UpdatedAt { get; set; } = VietnamTime.Now;
}

public class ChatLog
{
    public int Id { get; set; }

    public int? UserId { get; set; }
    public User? User { get; set; }

    [Required, MaxLength(100)]
    public string SessionId { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string UserQuestion { get; set; } = string.Empty;

    [Required, MaxLength(3000)]
    public string BotAnswer { get; set; } = string.Empty;

    public ChatLogStatus Status { get; set; } = ChatLogStatus.Success;

    public int LatencyMs { get; set; }

    public DateTime CreatedAt { get; set; } = VietnamTime.Now;
}
