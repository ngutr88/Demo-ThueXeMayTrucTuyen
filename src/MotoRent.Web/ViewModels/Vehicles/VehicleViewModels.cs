using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Enums;

namespace MotoRent.Web.ViewModels.Vehicles;

public class HomeIndexVm
{
    public IReadOnlyList<VehicleTypeListItemVm> Categories { get; init; } = Array.Empty<VehicleTypeListItemVm>();
    public IReadOnlyList<VehicleCardVm> FeaturedVehicles { get; init; } = Array.Empty<VehicleCardVm>();
    public DateTime DefaultPickupAt { get; init; }
    public DateTime DefaultReturnAt { get; init; }
}

public class VehicleFilterVm
{
    public string? Keyword { get; set; }
    public int? VehicleTypeId { get; set; }
    public string? Brand { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public DateTime? PickupAt { get; set; }
    public DateTime? ReturnAt { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 9;
}

public class VehicleCardVm
{
    public int Id { get; init; }
    public int VehicleTypeId { get; init; }
    public string VehicleTypeName { get; init; } = string.Empty;
    public string Brand { get; init; } = string.Empty;
    public string ModelName { get; init; } = string.Empty;
    public int ManufactureYear { get; init; }
    public string Color { get; init; } = string.Empty;
    public string MaskedPlate { get; init; } = string.Empty;
    public decimal DailyPrice { get; init; }
    public decimal DepositAmount { get; init; }
    public string ImageUrl { get; init; } = "/uploads/vehicles/scooter.svg";
    public string? Description { get; init; }
    public VehicleStatus Status { get; init; }
    public bool IsDateFiltered { get; init; }
    public int? EstimatedDays { get; init; }
    public decimal? EstimatedTotal { get; init; }
}

public class MiniCalendarDayVm
{
    public DateTime Date { get; init; }
    public bool IsBusy { get; init; }
    public bool IsSelected { get; init; }
    public bool IsToday { get; init; }
}

public class BookedSlotVm
{
    public DateTime From { get; init; }
    public DateTime To { get; init; }
    public RentalOrderStatus Status { get; init; }
}

public class VehicleCatalogResultVm
{
    public VehicleFilterVm Filter { get; init; } = new();
    public IReadOnlyList<VehicleCardVm> Items { get; init; } = Array.Empty<VehicleCardVm>();
    public int TotalItems { get; init; }
    public int TotalPages { get; init; }
    public bool HasValidDateFilter { get; init; }
    public string? DateValidationError { get; init; }
    public int? EstimatedDays { get; init; }
    public IReadOnlyList<VehicleTypeListItemVm> VehicleTypes { get; init; } = Array.Empty<VehicleTypeListItemVm>();
    public IReadOnlyList<string> Brands { get; init; } = Array.Empty<string>();
}

public class VehicleDetailVm
{
    public int Id { get; init; }
    public int VehicleTypeId { get; init; }
    public string VehicleTypeName { get; init; } = string.Empty;
    public string Brand { get; init; } = string.Empty;
    public string ModelName { get; init; } = string.Empty;
    public int ManufactureYear { get; init; }
    public string Color { get; init; } = string.Empty;
    public string DisplayLicensePlate { get; init; } = string.Empty;
    public bool IsPlateMasked { get; init; }
    public decimal DailyPrice { get; init; }
    public decimal DepositAmount { get; init; }
    public string ImageUrl { get; init; } = "/uploads/vehicles/scooter.svg";
    public string? Description { get; init; }
    public VehicleStatus Status { get; init; }
    public ManufacturerVehicleSpecs? ManufacturerSpecs { get; init; }

    public DateTime? PickupAt { get; init; }
    public DateTime? ReturnAt { get; init; }
    public bool HasValidDateSelection { get; init; }
    public bool IsSelectedSlotAvailable { get; init; } = true;
    public string? DateValidationError { get; init; }
    public int? EstimatedDays { get; init; }
    public decimal? EstimatedRentalAmount { get; init; }

    public IReadOnlyList<MiniCalendarDayVm> MiniCalendar14Days { get; init; } = Array.Empty<MiniCalendarDayVm>();
    public IReadOnlyList<BookedSlotVm> UpcomingBookedSlots { get; init; } = Array.Empty<BookedSlotVm>();
}

// =====================================================================
// ADMIN VIEW MODELS (UC04 - A02 & A03)
// =====================================================================

public class VehicleTypeListItemVm
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public decimal DefaultDeposit { get; init; }
    public string? Description { get; init; }
    public bool IsActive { get; init; }
    public int VehicleCount { get; init; }
    public int AvailableVehicleCount { get; init; }
}

public class VehicleTypeFormVm
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên loại xe.")]
    [MaxLength(80, ErrorMessage = "Tên loại xe tối đa 80 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mức cọc mặc định.")]
    [Range(typeof(decimal), "0", "50000000", ErrorMessage = "Mức cọc mặc định phải từ 0đ đến 50.000.000đ.")]
    public decimal DefaultDeposit { get; set; } = 1_000_000m;

    [MaxLength(300, ErrorMessage = "Mô tả tối đa 300 ký tự.")]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
}

public class AdminVehicleFilterVm
{
    public string? Keyword { get; set; }
    public int? VehicleTypeId { get; set; }
    public VehicleStatus? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class AdminVehicleListItemVm
{
    public int Id { get; init; }
    public string LicensePlate { get; init; } = string.Empty;
    public string Brand { get; init; } = string.Empty;
    public string ModelName { get; init; } = string.Empty;
    public int ManufactureYear { get; init; }
    public string Color { get; init; } = string.Empty;
    public string VehicleTypeName { get; init; } = string.Empty;
    public decimal DailyPrice { get; init; }
    public decimal DepositAmount { get; init; }
    public string ImageUrl { get; init; } = "/uploads/vehicles/scooter.svg";
    public VehicleStatus Status { get; init; }
    public int TotalOrdersCount { get; init; }
    public int UpcomingConfirmedOrdersCount { get; init; }
}

public class AdminVehicleListResultVm
{
    public AdminVehicleFilterVm Filter { get; init; } = new();
    public IReadOnlyList<AdminVehicleListItemVm> Items { get; init; } = Array.Empty<AdminVehicleListItemVm>();
    public int TotalItems { get; init; }
    public int TotalPages { get; init; }
    public int AvailableCount { get; init; }
    public int MaintenanceCount { get; init; }
    public int RetiredCount { get; init; }
    public IReadOnlyList<VehicleTypeListItemVm> VehicleTypes { get; init; } = Array.Empty<VehicleTypeListItemVm>();
}

public class VehicleFormVm
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn phân loại xe.")]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn phân loại xe hợp lệ.")]
    public int VehicleTypeId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập biển số xe.")]
    [MaxLength(20, ErrorMessage = "Biển số xe tối đa 20 ký tự.")]
    public string LicensePlate { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập hãng sản xuất.")]
    [MaxLength(50, ErrorMessage = "Hãng xe tối đa 50 ký tự.")]
    public string Brand { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên dòng xe.")]
    [MaxLength(100, ErrorMessage = "Tên dòng xe tối đa 100 ký tự.")]
    public string ModelName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập năm sản xuất.")]
    [Range(2010, 2035, ErrorMessage = "Năm sản xuất phải nằm trong khoảng 2010 – 2035.")]
    public int ManufactureYear { get; set; } = 2024;

    [Required(ErrorMessage = "Vui lòng nhập màu sắc xe.")]
    [MaxLength(50, ErrorMessage = "Màu xe tối đa 50 ký tự.")]
    public string Color { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập đơn giá thuê ngày.")]
    [Range(typeof(decimal), "10000", "10000000", ErrorMessage = "Đơn giá thuê phải từ 10.000đ đến 10.000.000đ/ngày.")]
    public decimal DailyPrice { get; set; } = 120_000m;

    [Required(ErrorMessage = "Vui lòng nhập mức tiền đặt cọc.")]
    [Range(typeof(decimal), "0", "50000000", ErrorMessage = "Tiền đặt cọc phải từ 0đ đến 50.000.000đ.")]
    public decimal DepositAmount { get; set; } = 1_500_000m;

    public string? ExistingImageUrl { get; set; }

    [MaxLength(300)]
    public string? PresetImageUrl { get; set; }

    public IFormFile? ImageFile { get; set; }

    [MaxLength(1000, ErrorMessage = "Mô tả chi tiết tối đa 1.000 ký tự.")]
    public string? Description { get; set; }

    public VehicleStatus Status { get; set; } = VehicleStatus.Available;

    public bool HasOrders { get; set; }
}
