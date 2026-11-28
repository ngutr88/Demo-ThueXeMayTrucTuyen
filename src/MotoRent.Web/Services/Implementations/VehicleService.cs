using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Common;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Vehicles;

namespace MotoRent.Web.Services.Implementations;

public class VehicleService : IVehicleService
{
    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };
    private const long MaxImageFileBytes = 5 * 1024 * 1024; // 5 MB

    private readonly MotoRentDbContext _db;
    private readonly RentalPolicyOptions _policy;
    private readonly IWebHostEnvironment _env;

    public VehicleService(
        MotoRentDbContext db,
        IOptions<RentalPolicyOptions> policyOptions,
        IWebHostEnvironment env)
    {
        _db = db;
        _policy = policyOptions.Value;
        _env = env;
    }

    // =========================================================================
    // UC02: TRA CỨU XE TRỐNG & CHI TIẾT XE KÈM LỊCH MINI 14 NGÀY
    // =========================================================================

    public async Task<HomeIndexVm> GetHomeIndexDataAsync()
    {
        var tomorrow = VietnamTime.Today.AddDays(1);
        var defaultPickup = tomorrow.AddHours(8);
        var defaultReturn = tomorrow.AddDays(1).AddHours(18);

        var categories = await GetVehicleTypesAsync(onlyActive: true);

        var availableCandidates = await _db.Vehicles
            .AsNoTracking()
            .Include(v => v.VehicleType)
            .Where(v => v.Status == VehicleStatus.Available && v.VehicleType != null && v.VehicleType.IsActive)
            .OrderBy(v => v.DailyPrice)
            .ThenBy(v => v.Id)
            .ToListAsync();

        var featuredEntities = SelectBalancedFeaturedVehicles(availableCandidates, maxCount: 6);

        var featuredCards = featuredEntities.Select(v => new VehicleCardVm
        {
            Id = v.Id,
            VehicleTypeId = v.VehicleTypeId,
            VehicleTypeName = v.VehicleType?.Name ?? string.Empty,
            Brand = v.Brand,
            ModelName = v.ModelName,
            ManufactureYear = v.ManufactureYear,
            Color = v.Color,
            MaskedPlate = LicensePlateMasker.Mask(v.LicensePlate, canViewFull: false),
            DailyPrice = v.DailyPrice,
            DepositAmount = v.DepositAmount,
            ImageUrl = VehicleImageCatalog.ResolveImageUrl(v.ImageUrl, v.VehicleType?.Name, v.Brand, v.ModelName, v.Color),
            Description = v.Description,
            Status = v.Status,
            IsDateFiltered = false
        }).ToList();

        return new HomeIndexVm
        {
            Categories = categories,
            FeaturedVehicles = featuredCards,
            DefaultPickupAt = defaultPickup,
            DefaultReturnAt = defaultReturn
        };
    }

    public async Task<VehicleCatalogResultVm> GetCatalogAsync(VehicleFilterVm filter)
    {
        filter.Page = Math.Max(1, filter.Page);
        filter.PageSize = Math.Clamp(filter.PageSize, 1, 24);

        var vehicleTypes = await GetVehicleTypesAsync(onlyActive: true);
        var brands = await _db.Vehicles
            .AsNoTracking()
            .Where(v => v.Status == VehicleStatus.Available)
            .Select(v => v.Brand)
            .Distinct()
            .OrderBy(b => b)
            .ToListAsync();

        var (hasValidDates, dateError, estimatedDays) = ValidateSearchDateRange(filter.PickupAt, filter.ReturnAt);

        var query = _db.Vehicles
            .AsNoTracking()
            .Include(v => v.VehicleType)
            .Where(v => v.Status == VehicleStatus.Available && v.VehicleType != null && v.VehicleType.IsActive);

        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var kw = filter.Keyword.Trim();
            query = query.Where(v =>
                v.ModelName.Contains(kw) ||
                v.Brand.Contains(kw) ||
                v.Color.Contains(kw) ||
                (v.Description != null && v.Description.Contains(kw)));
        }

        if (filter.VehicleTypeId.HasValue && filter.VehicleTypeId.Value > 0)
        {
            query = query.Where(v => v.VehicleTypeId == filter.VehicleTypeId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Brand))
        {
            var brand = filter.Brand.Trim();
            query = query.Where(v => v.Brand == brand);
        }

        if (filter.MinPrice.HasValue)
        {
            query = query.Where(v => v.DailyPrice >= filter.MinPrice.Value);
        }

        if (filter.MaxPrice.HasValue)
        {
            query = query.Where(v => v.DailyPrice <= filter.MaxPrice.Value);
        }

        // BR-06 & FR-08: Lọc xe trống theo khoảng nửa mở [PickupAt, ReturnAt)
        // Chỉ các đơn Confirmed và InProgress mới giữ lịch xe (Pending chưa giữ xe).
        if (hasValidDates)
        {
            var pickup = filter.PickupAt!.Value;
            var returnAt = filter.ReturnAt!.Value;

            query = query.Where(v => !v.RentalOrders.Any(o =>
                (o.Status == RentalOrderStatus.Confirmed || o.Status == RentalOrderStatus.InProgress) &&
                o.PickupExpectedAt < returnAt &&
                o.ReturnExpectedAt > pickup));
        }

        int totalItems = await query.CountAsync();
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)filter.PageSize));
        if (filter.Page > totalPages)
        {
            filter.Page = totalPages;
        }

        var pageEntities = await query
            .OrderBy(v => v.DailyPrice)
            .ThenBy(v => v.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var items = pageEntities.Select(v => new VehicleCardVm
        {
            Id = v.Id,
            VehicleTypeId = v.VehicleTypeId,
            VehicleTypeName = v.VehicleType?.Name ?? string.Empty,
            Brand = v.Brand,
            ModelName = v.ModelName,
            ManufactureYear = v.ManufactureYear,
            Color = v.Color,
            MaskedPlate = LicensePlateMasker.Mask(v.LicensePlate, canViewFull: false),
            DailyPrice = v.DailyPrice,
            DepositAmount = v.DepositAmount,
            ImageUrl = VehicleImageCatalog.ResolveImageUrl(v.ImageUrl, v.VehicleType?.Name, v.Brand, v.ModelName, v.Color),
            Description = v.Description,
            Status = v.Status,
            IsDateFiltered = hasValidDates,
            EstimatedDays = estimatedDays,
            EstimatedTotal = estimatedDays.HasValue ? estimatedDays.Value * v.DailyPrice : null
        }).ToList();

        return new VehicleCatalogResultVm
        {
            Filter = filter,
            Items = items,
            TotalItems = totalItems,
            TotalPages = totalPages,
            HasValidDateFilter = hasValidDates,
            DateValidationError = dateError,
            EstimatedDays = estimatedDays,
            VehicleTypes = vehicleTypes,
            Brands = brands
        };
    }

    public async Task<VehicleDetailVm?> GetVehicleDetailAsync(
        int id,
        DateTime? pickupAt,
        DateTime? returnAt,
        bool canViewFullPlate = false)
    {
        var vehicle = await _db.Vehicles
            .AsNoTracking()
            .Include(v => v.VehicleType)
            .FirstOrDefaultAsync(v => v.Id == id);

        // UC02 - E2: Không tồn tại hoặc đã Ngừng cho thuê -> trả null để Controller trả 404
        if (vehicle == null || vehicle.Status == VehicleStatus.Retired)
        {
            return null;
        }

        var today = VietnamTime.Today;
        var horizonEnd = today.AddDays(30);

        var upcomingOrders = await _db.RentalOrders
            .AsNoTracking()
            .Where(o =>
                o.VehicleId == id &&
                (o.Status == RentalOrderStatus.Confirmed || o.Status == RentalOrderStatus.InProgress) &&
                o.ReturnExpectedAt > today &&
                o.PickupExpectedAt < horizonEnd)
            .OrderBy(o => o.PickupExpectedAt)
            .Select(o => new BookedSlotVm
            {
                From = o.PickupExpectedAt,
                To = o.ReturnExpectedAt,
                Status = o.Status
            })
            .ToListAsync();

        var (hasValidDates, dateError, estimatedDays) = ValidateSearchDateRange(pickupAt, returnAt);
        bool isSlotAvailable = vehicle.Status == VehicleStatus.Available;

        if (hasValidDates && isSlotAvailable)
        {
            var p = pickupAt!.Value;
            var r = returnAt!.Value;
            bool hasConflict = await _db.RentalOrders
                .AsNoTracking()
                .AnyAsync(o =>
                    o.VehicleId == id &&
                    (o.Status == RentalOrderStatus.Confirmed || o.Status == RentalOrderStatus.InProgress) &&
                    o.PickupExpectedAt < r &&
                    o.ReturnExpectedAt > p);

            isSlotAvailable = !hasConflict;
        }

        // Xây dựng Thanh lịch mini 14 ngày tới (07:00 - 21:00 mỗi ngày)
        var miniCalendar = new List<MiniCalendarDayVm>(14);
        for (int i = 0; i < 14; i++)
        {
            var d = today.AddDays(i);
            var dayOpen = d.AddHours(_policy.OpenHour);
            var dayClose = d.AddHours(_policy.CloseHour);

            bool isBusy = vehicle.Status != VehicleStatus.Available ||
                          upcomingOrders.Any(slot => RentalPriceCalculator.IsOverlapping(slot.From, slot.To, dayOpen, dayClose));

            bool isSelected = hasValidDates &&
                              RentalPriceCalculator.IsOverlapping(pickupAt!.Value, returnAt!.Value, d, d.AddDays(1));

            miniCalendar.Add(new MiniCalendarDayVm
            {
                Date = d,
                IsBusy = isBusy,
                IsSelected = isSelected,
                IsToday = i == 0
            });
        }

        return new VehicleDetailVm
        {
            Id = vehicle.Id,
            VehicleTypeId = vehicle.VehicleTypeId,
            VehicleTypeName = vehicle.VehicleType?.Name ?? string.Empty,
            Brand = vehicle.Brand,
            ModelName = vehicle.ModelName,
            ManufactureYear = vehicle.ManufactureYear,
            Color = vehicle.Color,
            DisplayLicensePlate = LicensePlateMasker.Mask(vehicle.LicensePlate, canViewFullPlate),
            IsPlateMasked = !canViewFullPlate,
            DailyPrice = vehicle.DailyPrice,
            DepositAmount = vehicle.DepositAmount,
            ImageUrl = VehicleImageCatalog.ResolveImageUrl(vehicle.ImageUrl, vehicle.VehicleType?.Name, vehicle.Brand, vehicle.ModelName, vehicle.Color),
            Description = vehicle.Description,
            Status = vehicle.Status,
            ManufacturerSpecs = ManufacturerVehicleSpecCatalog.Find(vehicle.Brand, vehicle.ModelName),
            PickupAt = pickupAt,
            ReturnAt = returnAt,
            HasValidDateSelection = hasValidDates,
            IsSelectedSlotAvailable = isSlotAvailable,
            DateValidationError = dateError,
            EstimatedDays = estimatedDays,
            EstimatedRentalAmount = estimatedDays.HasValue ? estimatedDays.Value * vehicle.DailyPrice : null,
            MiniCalendar14Days = miniCalendar,
            UpcomingBookedSlots = upcomingOrders
        };
    }

    // =========================================================================
    // UC04 - A02: QUẢN TRỊ DANH MỤC LOẠI XE
    // =========================================================================

    public async Task<IReadOnlyList<VehicleTypeListItemVm>> GetVehicleTypesAsync(bool onlyActive = false)
    {
        var query = _db.VehicleTypes.AsNoTracking();
        if (onlyActive)
        {
            query = query.Where(vt => vt.IsActive);
        }

        return await query
            .OrderBy(vt => vt.Id)
            .Select(vt => new VehicleTypeListItemVm
            {
                Id = vt.Id,
                Name = vt.Name,
                DefaultDeposit = vt.DefaultDeposit,
                Description = vt.Description,
                IsActive = vt.IsActive,
                VehicleCount = vt.Vehicles.Count(),
                AvailableVehicleCount = vt.Vehicles.Count(v => v.Status == VehicleStatus.Available)
            })
            .ToListAsync();
    }

    public async Task<VehicleTypeFormVm?> GetVehicleTypeForEditAsync(int id)
    {
        var entity = await _db.VehicleTypes.AsNoTracking().FirstOrDefaultAsync(vt => vt.Id == id);
        if (entity == null)
        {
            return null;
        }

        return new VehicleTypeFormVm
        {
            Id = entity.Id,
            Name = entity.Name,
            DefaultDeposit = entity.DefaultDeposit,
            Description = entity.Description,
            IsActive = entity.IsActive
        };
    }

    public async Task<ServiceResult<int>> CreateVehicleTypeAsync(VehicleTypeFormVm model)
    {
        var normalizedName = model.Name.Trim();
        bool exists = await _db.VehicleTypes.AnyAsync(vt => vt.Name == normalizedName);
        if (exists)
        {
            return ServiceResult<int>.Fail($"Loại xe '{normalizedName}' đã tồn tại.", "DUPLICATE_TYPE");
        }

        var entity = new VehicleType
        {
            Name = normalizedName,
            DefaultDeposit = model.DefaultDeposit,
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
            IsActive = model.IsActive
        };

        _db.VehicleTypes.Add(entity);
        await _db.SaveChangesAsync();

        return ServiceResult<int>.Ok(entity.Id, $"Đã thêm loại xe '{entity.Name}' thành công.");
    }

    public async Task<ServiceResult> UpdateVehicleTypeAsync(VehicleTypeFormVm model)
    {
        var entity = await _db.VehicleTypes.FirstOrDefaultAsync(vt => vt.Id == model.Id);
        if (entity == null)
        {
            return ServiceResult.Fail("Không tìm thấy loại xe cần cập nhật.", "NOT_FOUND");
        }

        var normalizedName = model.Name.Trim();
        bool duplicate = await _db.VehicleTypes.AnyAsync(vt => vt.Id != model.Id && vt.Name == normalizedName);
        if (duplicate)
        {
            return ServiceResult.Fail($"Tên loại xe '{normalizedName}' đã được sử dụng.", "DUPLICATE_TYPE");
        }

        entity.Name = normalizedName;
        entity.DefaultDeposit = model.DefaultDeposit;
        entity.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
        entity.IsActive = model.IsActive;

        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đã cập nhật loại xe '{entity.Name}'.");
    }

    public async Task<ServiceResult> DeleteVehicleTypeAsync(int id)
    {
        var entity = await _db.VehicleTypes.FirstOrDefaultAsync(vt => vt.Id == id);
        if (entity == null)
        {
            return ServiceResult.Fail("Không tìm thấy loại xe.", "NOT_FOUND");
        }

        bool hasVehicles = await _db.Vehicles.AnyAsync(v => v.VehicleTypeId == id);
        if (hasVehicles)
        {
            return ServiceResult.Fail(
                $"Không thể xóa loại xe '{entity.Name}' vì đang có xe trực thuộc trong đội xe. Bạn có thể tắt kích hoạt loại xe này.",
                "TYPE_HAS_VEHICLES");
        }

        _db.VehicleTypes.Remove(entity);
        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đã xóa loại xe '{entity.Name}'.");
    }

    // =========================================================================
    // UC04 - A03: QUẢN TRỊ ĐỘI XE (CRUD, UPLOAD ẢNH, CHẶN XÓA CỨNG XE CÓ ĐƠN)
    // =========================================================================

    public async Task<AdminVehicleListResultVm> GetAdminVehiclesAsync(AdminVehicleFilterVm filter)
    {
        filter.Page = Math.Max(1, filter.Page);
        filter.PageSize = Math.Clamp(filter.PageSize, 1, 50);

        var vehicleTypes = await GetVehicleTypesAsync(onlyActive: false);
        var now = VietnamTime.Now;

        int availableCount = await _db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Available);
        int maintenanceCount = await _db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Maintenance);
        int retiredCount = await _db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Retired);

        var query = _db.Vehicles
            .AsNoTracking()
            .Include(v => v.VehicleType)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var kw = filter.Keyword.Trim();
            query = query.Where(v =>
                v.LicensePlate.Contains(kw) ||
                v.ModelName.Contains(kw) ||
                v.Brand.Contains(kw) ||
                v.Color.Contains(kw));
        }

        if (filter.VehicleTypeId.HasValue && filter.VehicleTypeId.Value > 0)
        {
            query = query.Where(v => v.VehicleTypeId == filter.VehicleTypeId.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(v => v.Status == filter.Status.Value);
        }

        int totalItems = await query.CountAsync();
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)filter.PageSize));
        if (filter.Page > totalPages)
        {
            filter.Page = totalPages;
        }

        var rawItems = await query
            .OrderByDescending(v => v.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(v => new
            {
                v.Id,
                v.LicensePlate,
                v.Brand,
                v.ModelName,
                v.ManufactureYear,
                v.Color,
                VehicleTypeName = v.VehicleType != null ? v.VehicleType.Name : string.Empty,
                v.DailyPrice,
                v.DepositAmount,
                v.ImageUrl,
                v.Status,
                TotalOrdersCount = v.RentalOrders.Count(),
                UpcomingConfirmedOrdersCount = v.RentalOrders.Count(o =>
                    (o.Status == RentalOrderStatus.Confirmed || o.Status == RentalOrderStatus.InProgress) &&
                    o.ReturnExpectedAt >= now)
            })
            .ToListAsync();

        var items = rawItems.Select(v => new AdminVehicleListItemVm
        {
            Id = v.Id,
            LicensePlate = v.LicensePlate,
            Brand = v.Brand,
            ModelName = v.ModelName,
            ManufactureYear = v.ManufactureYear,
            Color = v.Color,
            VehicleTypeName = v.VehicleTypeName,
            DailyPrice = v.DailyPrice,
            DepositAmount = v.DepositAmount,
            ImageUrl = VehicleImageCatalog.ResolveImageUrl(v.ImageUrl, v.VehicleTypeName, v.Brand, v.ModelName, v.Color),
            Status = v.Status,
            TotalOrdersCount = v.TotalOrdersCount,
            UpcomingConfirmedOrdersCount = v.UpcomingConfirmedOrdersCount
        }).ToList();

        return new AdminVehicleListResultVm
        {
            Filter = filter,
            Items = items,
            TotalItems = totalItems,
            TotalPages = totalPages,
            AvailableCount = availableCount,
            MaintenanceCount = maintenanceCount,
            RetiredCount = retiredCount,
            VehicleTypes = vehicleTypes
        };
    }

    public async Task<VehicleFormVm?> GetVehicleForEditAsync(int id)
    {
        var v = await _db.Vehicles
            .AsNoTracking()
            .Include(x => x.VehicleType)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (v == null)
        {
            return null;
        }

        bool hasOrders = await _db.RentalOrders.AnyAsync(o => o.VehicleId == id);
        var resolvedImg = VehicleImageCatalog.ResolveImageUrl(v.ImageUrl, v.VehicleType?.Name, v.Brand, v.ModelName, v.Color);

        return new VehicleFormVm
        {
            Id = v.Id,
            VehicleTypeId = v.VehicleTypeId,
            LicensePlate = v.LicensePlate,
            Brand = v.Brand,
            ModelName = v.ModelName,
            ManufactureYear = v.ManufactureYear,
            Color = v.Color,
            DailyPrice = v.DailyPrice,
            DepositAmount = v.DepositAmount,
            ExistingImageUrl = resolvedImg,
            PresetImageUrl = resolvedImg,
            Description = v.Description,
            Status = v.Status,
            HasOrders = hasOrders
        };
    }

    public async Task<ServiceResult<int>> CreateVehicleAsync(VehicleFormVm model)
    {
        var vehicleType = await _db.VehicleTypes.FirstOrDefaultAsync(vt => vt.Id == model.VehicleTypeId);
        if (vehicleType == null)
        {
            return ServiceResult<int>.Fail("Phân loại xe không hợp lệ.", "INVALID_TYPE");
        }

        var normalizedPlate = NormalizePlate(model.LicensePlate);
        bool duplicatePlate = await _db.Vehicles.AnyAsync(v => v.LicensePlate == normalizedPlate);
        if (duplicatePlate)
        {
            return ServiceResult<int>.Fail($"Biển số xe '{normalizedPlate}' đã tồn tại trong hệ thống.", "DUPLICATE_PLATE");
        }

        string imageUrl;
        if (model.ImageFile != null && model.ImageFile.Length > 0)
        {
            var uploadResult = await SaveUploadedImageAsync(model.ImageFile);
            if (!uploadResult.Success)
            {
                return ServiceResult<int>.Fail(uploadResult.Message, uploadResult.ErrorCode);
            }
            imageUrl = uploadResult.Data!;
        }
        else if (!string.IsNullOrWhiteSpace(model.PresetImageUrl))
        {
            imageUrl = VehicleImageCatalog.ResolveImageUrl(
                model.PresetImageUrl.Trim(), vehicleType.Name, model.Brand, model.ModelName, model.Color);
        }
        else
        {
            imageUrl = VehicleImageCatalog.ResolveImageUrl(
                null, vehicleType.Name, model.Brand, model.ModelName, model.Color);
        }

        var entity = new Vehicle
        {
            VehicleTypeId = model.VehicleTypeId,
            LicensePlate = normalizedPlate,
            Brand = model.Brand.Trim(),
            ModelName = model.ModelName.Trim(),
            ManufactureYear = model.ManufactureYear,
            Color = model.Color.Trim(),
            DailyPrice = model.DailyPrice,
            DepositAmount = model.DepositAmount,
            ImageUrl = imageUrl,
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
            Status = model.Status,
            CreatedAt = VietnamTime.Now
        };

        _db.Vehicles.Add(entity);
        await _db.SaveChangesAsync();

        return ServiceResult<int>.Ok(entity.Id, $"Đã thêm xe {entity.Brand} {entity.ModelName} ({entity.LicensePlate}) thành công.");
    }

    public async Task<ServiceResult> UpdateVehicleAsync(VehicleFormVm model)
    {
        var entity = await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == model.Id);
        if (entity == null)
        {
            return ServiceResult.Fail("Không tìm thấy xe cần chỉnh sửa.", "NOT_FOUND");
        }

        var vehicleType = await _db.VehicleTypes.FirstOrDefaultAsync(vt => vt.Id == model.VehicleTypeId);
        if (vehicleType == null)
        {
            return ServiceResult.Fail("Phân loại xe không hợp lệ.", "INVALID_TYPE");
        }

        var normalizedPlate = NormalizePlate(model.LicensePlate);
        bool duplicatePlate = await _db.Vehicles.AnyAsync(v => v.Id != model.Id && v.LicensePlate == normalizedPlate);
        if (duplicatePlate)
        {
            return ServiceResult.Fail($"Biển số xe '{normalizedPlate}' đã thuộc về một xe khác.", "DUPLICATE_PLATE");
        }

        if (model.ImageFile != null && model.ImageFile.Length > 0)
        {
            var uploadResult = await SaveUploadedImageAsync(model.ImageFile);
            if (!uploadResult.Success)
            {
                return ServiceResult.Fail(uploadResult.Message, uploadResult.ErrorCode);
            }
            entity.ImageUrl = uploadResult.Data!;
        }
        else if (!string.IsNullOrWhiteSpace(model.PresetImageUrl))
        {
            entity.ImageUrl = VehicleImageCatalog.ResolveImageUrl(
                model.PresetImageUrl.Trim(), vehicleType.Name, model.Brand, model.ModelName, model.Color);
        }
        else if (string.IsNullOrWhiteSpace(entity.ImageUrl))
        {
            entity.ImageUrl = VehicleImageCatalog.ResolveImageUrl(
                null, vehicleType.Name, model.Brand, model.ModelName, model.Color);
        }

        entity.VehicleTypeId = model.VehicleTypeId;
        entity.LicensePlate = normalizedPlate;
        entity.Brand = model.Brand.Trim();
        entity.ModelName = model.ModelName.Trim();
        entity.ManufactureYear = model.ManufactureYear;
        entity.Color = model.Color.Trim();
        entity.DailyPrice = model.DailyPrice;
        entity.DepositAmount = model.DepositAmount;
        entity.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
        entity.Status = model.Status;

        await _db.SaveChangesAsync();

        var warning = await BuildActiveOrdersWarningIfNotAvailableAsync(entity.Id, entity.Status);
        return ServiceResult.Ok(
            string.IsNullOrEmpty(warning)
                ? $"Đã lưu thông tin xe {entity.Brand} {entity.ModelName} ({entity.LicensePlate})."
                : $"Đã lưu thông tin xe ({entity.LicensePlate}). {warning}");
    }

    public async Task<ServiceResult> ChangeVehicleStatusAsync(int id, VehicleStatus newStatus)
    {
        var entity = await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == id);
        if (entity == null)
        {
            return ServiceResult.Fail("Không tìm thấy xe.", "NOT_FOUND");
        }

        entity.Status = newStatus;
        await _db.SaveChangesAsync();

        var warning = await BuildActiveOrdersWarningIfNotAvailableAsync(entity.Id, newStatus);
        var statusLabel = newStatus switch
        {
            VehicleStatus.Available => "Sẵn sàng",
            VehicleStatus.Maintenance => "Đang bảo trì",
            VehicleStatus.Retired => "Ngừng cho thuê",
            _ => newStatus.ToString()
        };

        return ServiceResult.Ok(
            string.IsNullOrEmpty(warning)
                ? $"Đã chuyển xe {entity.LicensePlate} sang trạng thái '{statusLabel}'."
                : $"Đã chuyển xe {entity.LicensePlate} sang '{statusLabel}'. {warning}");
    }

    public async Task<ServiceResult> DeleteVehicleAsync(int id)
    {
        var entity = await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == id);
        if (entity == null)
        {
            return ServiceResult.Fail("Không tìm thấy xe.", "NOT_FOUND");
        }

        // FR-17 & BR-19: Tuyệt đối chặn xóa vật lý xe đã từng phát sinh đơn thuê
        bool hasOrders = await _db.RentalOrders.AnyAsync(o => o.VehicleId == id);
        if (hasOrders)
        {
            return ServiceResult.Fail(
                $"Không thể xóa cứng xe '{entity.LicensePlate}' vì đã phát sinh lịch sử đơn thuê. Vui lòng chuyển trạng thái sang 'Ngừng cho thuê' để ẩn khỏi danh mục đặt mới.",
                "VEHICLE_HAS_ORDERS");
        }

        _db.Vehicles.Remove(entity);
        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đã xóa vĩnh viễn xe '{entity.LicensePlate}' (chưa từng có đơn thuê).");
    }

    // =========================================================================
    // PRIVATE HELPERS
    // =========================================================================

    private (bool HasValidDates, string? ErrorMessage, int? EstimatedDays) ValidateSearchDateRange(
        DateTime? pickupAt,
        DateTime? returnAt)
    {
        if (!pickupAt.HasValue && !returnAt.HasValue)
        {
            return (false, null, null);
        }

        if (!pickupAt.HasValue || !returnAt.HasValue)
        {
            return (false, "Vui lòng chọn đầy đủ cả ngày giờ nhận xe và ngày giờ trả xe.", null);
        }

        var pickup = pickupAt.Value;
        var ret = returnAt.Value;

        if (pickup < VietnamTime.Now.AddMinutes(-15))
        {
            return (false, "Thời điểm nhận xe tra cứu không được nằm trong quá khứ.", null);
        }

        if (!VietnamTime.IsWithinStoreHours(pickup, _policy.OpenHour, _policy.CloseHour) ||
            !VietnamTime.IsWithinStoreHours(ret, _policy.OpenHour, _policy.CloseHour))
        {
            return (false, $"Cửa hàng chỉ giao và nhận xe trong khung giờ mở cửa {_policy.OpenHour:00}:00 – {_policy.CloseHour:00}:00.", null);
        }

        if (ret < pickup.AddMinutes(_policy.MinRentalDurationMinutes))
        {
            return (false, $"Thời điểm trả xe phải sau thời điểm nhận xe tối thiểu {_policy.MinRentalDurationMinutes} phút.", null);
        }

        int days = RentalPriceCalculator.CalculateRentalDays(pickup, ret);
        return (true, null, days);
    }

    private async Task<string?> BuildActiveOrdersWarningIfNotAvailableAsync(int vehicleId, VehicleStatus status)
    {
        if (status == VehicleStatus.Available)
        {
            return null;
        }

        var now = VietnamTime.Now;
        var affectedOrderCodes = await _db.RentalOrders
            .AsNoTracking()
            .Where(o =>
                o.VehicleId == vehicleId &&
                (o.Status == RentalOrderStatus.Confirmed || o.Status == RentalOrderStatus.InProgress) &&
                o.ReturnExpectedAt >= now)
            .OrderBy(o => o.PickupExpectedAt)
            .Select(o => o.OrderCode)
            .ToListAsync();

        if (affectedOrderCodes.Count == 0)
        {
            return null;
        }

        return $"CẢNH BÁO: Xe đang có {affectedOrderCodes.Count} đơn giữ lịch sắp tới/đang thuê ({string.Join(", ", affectedOrderCodes)}). Vui lòng kiểm tra và liên hệ khách hàng!";
    }

    private async Task<ServiceResult<string>> SaveUploadedImageAsync(IFormFile file)
    {
        if (file.Length > MaxImageFileBytes)
        {
            return ServiceResult<string>.Fail("Ảnh tải lên vượt quá dung lượng tối đa 5MB.", "IMAGE_TOO_LARGE");
        }

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedImageExtensions.Contains(ext))
        {
            return ServiceResult<string>.Fail("Chỉ chấp nhận tệp ảnh định dạng .jpg, .jpeg, .png hoặc .webp.", "INVALID_IMAGE_TYPE");
        }

        var webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
            ? Path.Combine(AppContext.BaseDirectory, "wwwroot")
            : _env.WebRootPath;

        var uploadDir = Path.Combine(webRoot, "uploads", "vehicles");
        Directory.CreateDirectory(uploadDir);

        var safeFileName = $"veh-{VietnamTime.Now:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..8]}{ext.ToLowerInvariant()}";
        var physicalPath = Path.Combine(uploadDir, safeFileName);

        await using var stream = new FileStream(physicalPath, FileMode.Create);
        await file.CopyToAsync(stream);

        return ServiceResult<string>.Ok($"/uploads/vehicles/{safeFileName}");
    }

    private static string NormalizePlate(string plate) =>
        plate.Trim().ToUpperInvariant();

    private static List<Vehicle> SelectBalancedFeaturedVehicles(IReadOnlyList<Vehicle> available, int maxCount)
    {
        if (available.Count <= maxCount)
        {
            return available.ToList();
        }

        // Lượt 1: Chọn đại diện đa dạng từ tất cả các nhóm xe (Xe số, Tay ga, Côn tay, Xe điện) và không trùng dòng xe
        var byType = available
            .GroupBy(v => v.VehicleTypeId)
            .OrderBy(g => g.Key)
            .Select(g => new Queue<Vehicle>(g))
            .ToList();

        var picked = new List<Vehicle>(maxCount);
        var pickedIds = new HashSet<int>();
        var seenModelFamilies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        bool addedInRound = true;
        while (picked.Count < maxCount && addedInRound)
        {
            addedInRound = false;
            foreach (var queue in byType)
            {
                while (queue.Count > 0)
                {
                    var candidate = queue.Dequeue();
                    var familyKey = GetModelFamilyKey(candidate.Brand, candidate.ModelName);
                    if (seenModelFamilies.Add(familyKey))
                    {
                        picked.Add(candidate);
                        pickedIds.Add(candidate.Id);
                        addedInRound = true;
                        break;
                    }
                }

                if (picked.Count >= maxCount)
                {
                    break;
                }
            }
        }

        // Lượt 2: Bù thêm nếu danh mục có ít hơn maxCount dòng xe khác nhau
        foreach (var v in available)
        {
            if (picked.Count >= maxCount)
            {
                break;
            }

            if (pickedIds.Add(v.Id))
            {
                picked.Add(v);
            }
        }

        return picked;
    }

    private static string GetModelFamilyKey(string brand, string modelName)
    {
        var tokens = modelName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var head = tokens.Length >= 2 ? $"{tokens[0]} {tokens[1]}" : modelName;
        return $"{brand.Trim()}:{head}";
    }
}
