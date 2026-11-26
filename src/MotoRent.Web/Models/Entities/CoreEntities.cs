using System.ComponentModel.DataAnnotations;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Enums;

namespace MotoRent.Web.Models.Entities;

public class User
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string PhoneNumber { get; set; } = string.Empty;

    [MaxLength(250)]
    public string? Address { get; set; }

    [MaxLength(30)]
    public string? DriverLicenseNo { get; set; }

    [Required, MaxLength(500)]
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Customer;

    public bool IsActive { get; set; } = true;

    public int FailedLoginCount { get; set; }

    public DateTime? LockoutEnd { get; set; }

    public int LateCancelOrNoShowCount { get; set; }

    public DateTime CreatedAt { get; set; } = VietnamTime.Now;

    public ICollection<RentalOrder> RentalOrders { get; set; } = new List<RentalOrder>();
    public ICollection<Payment> RecordedPayments { get; set; } = new List<Payment>();
    public ICollection<HandoverRecord> HandoverRecords { get; set; } = new List<HandoverRecord>();
    public ICollection<CancelRequest> ProcessedCancelRequests { get; set; } = new List<CancelRequest>();
    public ICollection<OrderStatusHistory> ChangedStatusHistories { get; set; } = new List<OrderStatusHistory>();
    public ICollection<ChatLog> ChatLogs { get; set; } = new List<ChatLog>();
}

public class VehicleType
{
    public int Id { get; set; }

    [Required, MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    public decimal DefaultDeposit { get; set; } = 1_000_000m;

    [MaxLength(300)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<Vehicle> Vehicles { get; set; } = new List<Vehicle>();
}

public class Vehicle
{
    public int Id { get; set; }

    public int VehicleTypeId { get; set; }
    public VehicleType? VehicleType { get; set; }

    [Required, MaxLength(20)]
    public string LicensePlate { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string Brand { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string ModelName { get; set; } = string.Empty;

    public int ManufactureYear { get; set; }

    [Required, MaxLength(50)]
    public string Color { get; set; } = string.Empty;

    public decimal DailyPrice { get; set; }

    public decimal DepositAmount { get; set; }

    [MaxLength(300)]
    public string? ImageUrl { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    public VehicleStatus Status { get; set; } = VehicleStatus.Available;

    public DateTime? LastScheduleSyncAt { get; set; }

    public DateTime CreatedAt { get; set; } = VietnamTime.Now;

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<RentalOrder> RentalOrders { get; set; } = new List<RentalOrder>();
}
