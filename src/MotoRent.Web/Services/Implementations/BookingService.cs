using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Common;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Admin;
using MotoRent.Web.ViewModels.Booking;

namespace MotoRent.Web.Services.Implementations;

public class BookingService : IBookingService
{
    private readonly MotoRentDbContext _db;
    private readonly IPaymentService _paymentService;
    private readonly RentalPolicyOptions _policy;

    public BookingService(
        MotoRentDbContext db,
        IPaymentService paymentService,
        IOptions<RentalPolicyOptions> policyOptions)
    {
        _db = db;
        _paymentService = paymentService;
        _policy = policyOptions.Value;
    }

    public async Task<AvailabilityCheckResultVm> CheckAvailabilityAsync(int vehicleId, DateTime pickupAt, DateTime returnAt)
    {
        if (vehicleId <= 0)
        {
            return new AvailabilityCheckResultVm
            {
                IsValidInput = false,
                IsAvailable = false,
                ErrorCode = "INVALID_TIME_RANGE",
                Message = "Thông tin xe hoặc khoảng thời gian kiểm tra không hợp lệ."
            };
        }

        pickupAt = DateTime.SpecifyKind(pickupAt, DateTimeKind.Unspecified);
        returnAt = DateTime.SpecifyKind(returnAt, DateTimeKind.Unspecified);

        var now = VietnamTime.Now;

        // BR-05: Kiểm tra khung giờ mở cửa (07:00 - 21:00), cách hiện tại >= 30 phút và thời lượng thuê tối thiểu >= 60 phút
        if (pickupAt < now.AddMinutes(_policy.MinAdvanceBookingMinutes)
            || returnAt < pickupAt.AddMinutes(_policy.MinRentalDurationMinutes)
            || !VietnamTime.IsWithinStoreHours(pickupAt, _policy.OpenHour, _policy.CloseHour)
            || !VietnamTime.IsWithinStoreHours(returnAt, _policy.OpenHour, _policy.CloseHour))
        {
            return new AvailabilityCheckResultVm
            {
                IsValidInput = false,
                IsAvailable = false,
                ErrorCode = "INVALID_TIME_RANGE",
                Message = $"Giờ nhận và trả xe phải nằm trong khung mở cửa {_policy.OpenHour:00}:00 – {_policy.CloseHour:00}:00, cách hiện tại ít nhất {_policy.MinAdvanceBookingMinutes} phút và thời lượng thuê tối thiểu {_policy.MinRentalDurationMinutes} phút."
            };
        }

        var vehicle = await _db.Vehicles
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == vehicleId);

        if (vehicle is null)
        {
            return new AvailabilityCheckResultVm
            {
                IsValidInput = false,
                IsAvailable = false,
                ErrorCode = "VEHICLE_NOT_FOUND",
                Message = "Không tìm thấy thông tin chiếc xe cần đặt thuê."
            };
        }

        if (vehicle.Status != VehicleStatus.Available)
        {
            return new AvailabilityCheckResultVm
            {
                IsValidInput = true,
                IsAvailable = false,
                ErrorCode = "VEHICLE_NOT_AVAILABLE",
                Message = "Chiếc xe này hiện đang bảo trì định kỳ hoặc tạm ngừng cho thuê. Vui lòng chọn mẫu xe khác."
            };
        }

        // BR-06: Kiểm tra giao khoảng nửa mở [Start, End) với các đơn đang giữ lịch (Confirmed hoặc InProgress)
        var conflictOrder = await _db.RentalOrders
            .AsNoTracking()
            .Where(o => o.VehicleId == vehicleId
                     && (o.Status == RentalOrderStatus.Confirmed || o.Status == RentalOrderStatus.InProgress)
                     && o.PickupExpectedAt < returnAt
                     && o.ReturnExpectedAt > pickupAt)
            .OrderBy(o => o.PickupExpectedAt)
            .FirstOrDefaultAsync();

        if (conflictOrder is not null)
        {
            return new AvailabilityCheckResultVm
            {
                IsValidInput = true,
                IsAvailable = false,
                ErrorCode = "VEHICLE_SCHEDULE_CONFLICT",
                Message = $"Xe đã có lịch được giữ từ {conflictOrder.PickupExpectedAt:HH:mm dd/MM/yyyy} đến {conflictOrder.ReturnExpectedAt:HH:mm dd/MM/yyyy}. Vui lòng chọn khung giờ khác.",
                ConflictWindow = new ConflictWindowVm
                {
                    From = conflictOrder.PickupExpectedAt,
                    To = conflictOrder.ReturnExpectedAt
                }
            };
        }

        int totalMinutes = RentalPriceCalculator.CalculateTotalMinutes(pickupAt, returnAt);
        int rentalDays = RentalPriceCalculator.CalculateRentalDays(pickupAt, returnAt);
        decimal expectedRentalAmount = RentalPriceCalculator.CalculateExpectedRentalAmount(pickupAt, returnAt, vehicle.DailyPrice);

        return new AvailabilityCheckResultVm
        {
            IsValidInput = true,
            IsAvailable = true,
            Message = $"Xe còn trống lịch từ {pickupAt:HH:mm dd/MM/yyyy} đến {returnAt:HH:mm dd/MM/yyyy}.",
            TotalMinutes = totalMinutes,
            RentalDays = rentalDays,
            UnitPrice = vehicle.DailyPrice,
            ExpectedRentalAmount = expectedRentalAmount,
            RequiredDeposit = vehicle.DepositAmount
        };
    }

    public async Task<CreateBookingVm?> PrepareCreateBookingVmAsync(
        int vehicleId,
        int userId,
        DateTime? pickupAt,
        DateTime? returnAt)
    {
        var vehicle = await _db.Vehicles
            .AsNoTracking()
            .Include(v => v.VehicleType)
            .FirstOrDefaultAsync(v => v.Id == vehicleId && v.Status == VehicleStatus.Available);

        if (vehicle is null)
        {
            return null;
        }

        var defaultPickup = VietnamTime.Today.AddDays(1).AddHours(Math.Max(8, _policy.OpenHour));
        var resolvedPickup = pickupAt.HasValue
            ? DateTime.SpecifyKind(pickupAt.Value, DateTimeKind.Unspecified)
            : defaultPickup;
        var resolvedReturn = returnAt.HasValue
            ? DateTime.SpecifyKind(returnAt.Value, DateTimeKind.Unspecified)
            : resolvedPickup.AddDays(1);

        var vm = new CreateBookingVm
        {
            VehicleId = vehicle.Id,
            PickupAt = resolvedPickup,
            ReturnAt = resolvedReturn
        };

        await PopulateCreateBookingDisplayAsync(vm, userId);
        return vm;
    }

    public async Task PopulateCreateBookingDisplayAsync(CreateBookingVm model, int userId)
    {
        var vehicle = await _db.Vehicles
            .AsNoTracking()
            .Include(v => v.VehicleType)
            .FirstOrDefaultAsync(v => v.Id == model.VehicleId);

        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (vehicle is not null)
        {
            model.VehicleName = $"{vehicle.Brand} {vehicle.ModelName}";
            model.VehicleTypeName = vehicle.VehicleType?.Name ?? "Xe máy";
            model.DisplayLicensePlate = LicensePlateMasker.Mask(vehicle.LicensePlate, canViewFull: false);
            model.VehicleImageUrl = VehicleImageCatalog.ResolveImageUrl(vehicle.ImageUrl, vehicle.VehicleType?.Name, vehicle.Brand, vehicle.ModelName, vehicle.Color);
            model.ManufactureYear = vehicle.ManufactureYear;
            model.Color = vehicle.Color;
            model.DailyPrice = vehicle.DailyPrice;
            model.DepositAmount = vehicle.DepositAmount;
        }

        if (user is not null)
        {
            model.CustomerFullName = user.FullName;
            model.CustomerPhone = user.PhoneNumber;
            model.CustomerEmail = user.Email;
            model.CustomerDriverLicenseNo = user.DriverLicenseNo;
        }

        var check = await CheckAvailabilityAsync(model.VehicleId, model.PickupAt, model.ReturnAt);
        model.IsInitiallyAvailable = check.IsValidInput && check.IsAvailable;
        model.InitialAvailabilityMessage = check.Message;

        if (check.IsValidInput && check.IsAvailable)
        {
            model.EstimatedDays = check.RentalDays;
            model.EstimatedRentalAmount = check.ExpectedRentalAmount;
        }
        else if (model.ReturnAt > model.PickupAt && model.DailyPrice > 0)
        {
            model.EstimatedDays = RentalPriceCalculator.CalculateRentalDays(model.PickupAt, model.ReturnAt);
            model.EstimatedRentalAmount = RentalPriceCalculator.CalculateExpectedRentalAmount(model.PickupAt, model.ReturnAt, model.DailyPrice);
        }
        else
        {
            model.EstimatedDays = 1;
            model.EstimatedRentalAmount = model.DailyPrice;
        }
    }

    public async Task<ServiceResult<RentalOrder>> CreateOrderAsync(int userId, CreateBookingVm model)
    {
        await using IDbContextTransaction? tx = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted)
            : null;
        try
        {
            var pickupAt = DateTime.SpecifyKind(model.PickupAt, DateTimeKind.Unspecified);
            var returnAt = DateTime.SpecifyKind(model.ReturnAt, DateTimeKind.Unspecified);

            // BR-23: serialize requests for the same customer before checking duplicates/count.
            // HOLDLOCK keeps the key lock until SaveChanges and commit complete.
            var users = _db.Database.IsSqlServer()
                ? _db.Users.FromSqlInterpolated($"SELECT * FROM [Users] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {userId}")
                : _db.Users.Where(u => u.Id == userId);
            var user = await users.AsNoTracking().FirstOrDefaultAsync(u => u.IsActive);

            if (user is null)
            {
                return ServiceResult<RentalOrder>.Fail("Tài khoản khách hàng không hợp lệ hoặc đã tạm khóa.", "INVALID_USER");
            }

            // Tái kiểm tra toàn bộ điều kiện hợp lệ khung giờ, xe Available & lịch trống
            var availability = await CheckAvailabilityAsync(model.VehicleId, pickupAt, returnAt);
            if (!availability.IsValidInput || !availability.IsAvailable)
            {
                return ServiceResult<RentalOrder>.Fail(availability.Message, availability.ErrorCode);
            }

            var now = VietnamTime.Now;

            // BR-23 (1): Chặn cùng khách hàng gửi đúp đơn Pending đang mở trên cùng xe giao cắt thời gian
            bool hasDuplicatePending = await _db.RentalOrders
                .AsNoTracking()
                .AnyAsync(o => o.UserId == userId
                            && o.VehicleId == model.VehicleId
                            && o.Status == RentalOrderStatus.Pending
                            && o.PickupExpectedAt >= now
                            && o.PickupExpectedAt < returnAt
                            && o.ReturnExpectedAt > pickupAt);

            if (hasDuplicatePending)
            {
                return ServiceResult<RentalOrder>.Fail(
                    "Bạn đã có một đơn đang Chờ xác nhận cho chiếc xe này trong khoảng thời gian giao nhau.",
                    "DUPLICATE_PENDING_ORDER");
            }

            // BR-23 (2): Giới hạn tối đa số đơn Pending đang mở trên mỗi khách hàng (mặc định 3 đơn)
            int activePendingCount = await _db.RentalOrders
                .AsNoTracking()
                .CountAsync(o => o.UserId == userId
                              && o.Status == RentalOrderStatus.Pending
                              && o.PickupExpectedAt >= now);

            if (activePendingCount >= _policy.MaxPendingOrdersPerCustomer)
            {
                return ServiceResult<RentalOrder>.Fail(
                    $"Mỗi khách hàng chỉ được mở tối đa {_policy.MaxPendingOrdersPerCustomer} đơn đang chờ xác nhận cùng lúc. Vui lòng chờ cửa hàng duyệt hoặc tự hủy bớt đơn chờ chưa cần thiết.",
                    "MAX_PENDING_EXCEEDED");
            }

            string orderCode = await GenerateUniqueOrderCodeAsync(now);

            var order = new RentalOrder
            {
                OrderCode = orderCode,
                UserId = userId,
                VehicleId = model.VehicleId,
                PickupExpectedAt = pickupAt,
                ReturnExpectedAt = returnAt,
                RentalDays = availability.RentalDays,
                UnitPriceSnapshot = availability.UnitPrice,
                ExpectedRentalAmount = availability.ExpectedRentalAmount,
                RequiredDeposit = availability.RequiredDeposit,
                Status = RentalOrderStatus.Pending,
                CancelSubType = CancelSubType.None,
                HasUnreadCustomerUpdate = false,
                CustomerNote = TruncateOrNull(model.CustomerNote, 500),
                CreatedAt = now
            };

            order.StatusHistories.Add(new OrderStatusHistory
            {
                OldStatus = null,
                NewStatus = RentalOrderStatus.Pending,
                ChangedByUserId = userId,
                Note = Truncate("Khách hàng tạo yêu cầu đặt thuê xe trực tuyến.", 500),
                ChangedAt = now
            });

            _db.RentalOrders.Add(order);
            await _db.SaveChangesAsync();
            if (tx is not null)
            {
                await tx.CommitAsync();
            }

            return ServiceResult<RentalOrder>.Ok(order, $"Đã tạo yêu cầu đặt xe {order.OrderCode} thành công!");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && sql.Number is 1205 or 2601 or 2627)
        {
            await SafeRollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return ServiceResult<RentalOrder>.Fail("Yêu cầu đặt xe bị xung đột với thao tác khác. Vui lòng tải lại danh sách đơn trước khi thử lại.", "CONCURRENCY_CONFLICT");
        }
        catch (SqlException ex) when (ex.Number is 1205 or 2601 or 2627)
        {
            await SafeRollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return ServiceResult<RentalOrder>.Fail("Yêu cầu đặt xe bị xung đột với thao tác khác. Vui lòng tải lại danh sách đơn trước khi thử lại.", "CONCURRENCY_CONFLICT");
        }
    }

    public async Task<int> ExpireOverduePendingOrdersAsync()
    {
        var now = VietnamTime.Now;
        var overdueOrders = await _db.RentalOrders
            .Where(o => o.Status == RentalOrderStatus.Pending && o.PickupExpectedAt < now)
            .ToListAsync();

        if (overdueOrders.Count == 0)
        {
            return 0;
        }

        var autoCloseReason = Truncate("Đơn tự động đóng do quá thời gian nhận xe dự kiến mà chưa được xác nhận.", 500);
        foreach (var order in overdueOrders)
        {
            order.Status = RentalOrderStatus.Cancelled;
            order.CancelSubType = CancelSubType.ExpiredPending;
            order.HasUnreadCustomerUpdate = true;
            order.RejectOrCancelReason = autoCloseReason;

            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                RentalOrderId = order.Id,
                OldStatus = RentalOrderStatus.Pending,
                NewStatus = RentalOrderStatus.Cancelled,
                ChangedByUserId = null,
                Note = autoCloseReason,
                ChangedAt = now
            });
        }

        await _db.SaveChangesAsync();
        return overdueOrders.Count;
    }

    public async Task<MyOrderListVm> GetCustomerOrdersAsync(int userId, RentalOrderStatus? statusFilter)
    {
        var allUserOrders = await _db.RentalOrders
            .AsNoTracking()
            .Include(o => o.Vehicle)
                .ThenInclude(v => v!.VehicleType)
            .Include(o => o.CancelRequests)
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .ToListAsync();

        var filtered = statusFilter.HasValue
            ? allUserOrders.Where(o => o.Status == statusFilter.Value).ToList()
            : allUserOrders;

        var items = filtered.Select(o =>
        {
            bool canViewFullPlate = CanCustomerViewFullPlate(o.Status);
            return new MyOrderItemVm
            {
                Id = o.Id,
                OrderCode = o.OrderCode,
                VehicleId = o.VehicleId,
                VehicleName = o.Vehicle is not null ? $"{o.Vehicle.Brand} {o.Vehicle.ModelName}" : "Xe máy",
                VehicleTypeName = o.Vehicle?.VehicleType?.Name ?? "Xe máy",
                VehicleImageUrl = o.Vehicle is not null ? VehicleImageCatalog.ResolveImageUrl(o.Vehicle.ImageUrl, o.Vehicle.VehicleType?.Name, o.Vehicle.Brand, o.Vehicle.ModelName, o.Vehicle.Color) : null,
                DisplayLicensePlate = LicensePlateMasker.Mask(o.Vehicle?.LicensePlate, canViewFullPlate),
                IsPlateMasked = !canViewFullPlate,
                PickupExpectedAt = o.PickupExpectedAt,
                ReturnExpectedAt = o.ReturnExpectedAt,
                RentalDays = o.RentalDays,
                UnitPriceSnapshot = o.UnitPriceSnapshot,
                ExpectedRentalAmount = o.ExpectedRentalAmount,
                RequiredDeposit = o.RequiredDeposit,
                Status = o.Status,
                CancelSubType = o.CancelSubType,
                HasUnreadCustomerUpdate = o.HasUnreadCustomerUpdate,
                HasPendingCancelRequest = o.CancelRequests.Any(c => c.Status == CancelRequestStatus.Pending),
                CreatedAt = o.CreatedAt
            };
        }).ToList();

        return new MyOrderListVm
        {
            CurrentStatusFilter = statusFilter,
            TotalCount = allUserOrders.Count,
            PendingCount = allUserOrders.Count(o => o.Status == RentalOrderStatus.Pending),
            ConfirmedCount = allUserOrders.Count(o => o.Status == RentalOrderStatus.Confirmed),
            InProgressCount = allUserOrders.Count(o => o.Status == RentalOrderStatus.InProgress),
            CompletedCount = allUserOrders.Count(o => o.Status == RentalOrderStatus.Completed),
            CancelledOrRejectedCount = allUserOrders.Count(o => o.Status is RentalOrderStatus.Cancelled or RentalOrderStatus.Rejected),
            Items = items
        };
    }

    public async Task<ServiceResult<MyOrderDetailVm>> GetCustomerOrderDetailAsync(
        int orderId,
        int userId,
        bool bookingJustCreated = false)
    {
        var order = await _db.RentalOrders
            .Include(o => o.Vehicle)
                .ThenInclude(v => v!.VehicleType)
            .Include(o => o.CancelRequests)
            .Include(o => o.HandoverRecords)
                .ThenInclude(h => h.Admin)
            .Include(o => o.StatusHistories)
                .ThenInclude(s => s.ChangedByUser)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order is null)
        {
            return ServiceResult<MyOrderDetailVm>.Fail("Không tìm thấy đơn thuê.", "NOT_FOUND");
        }

        // BR-16, TC-26: Kiểm tra quyền sở hữu đơn ở tầng Server
        if (order.UserId != userId)
        {
            return ServiceResult<MyOrderDetailVm>.Fail("Bạn không có quyền xem đơn thuê của khách hàng khác.", "FORBIDDEN");
        }

        if (order.HasUnreadCustomerUpdate)
        {
            order.HasUnreadCustomerUpdate = false;
            await _db.SaveChangesAsync();
        }

        bool canViewFullPlate = CanCustomerViewFullPlate(order.Status);
        var financialSummary = await _paymentService.GetOrderFinancialSummaryAsync(order.Id);

        var vm = new MyOrderDetailVm
        {
            Id = order.Id,
            OrderCode = order.OrderCode,
            VehicleId = order.VehicleId,
            VehicleName = order.Vehicle is not null ? $"{order.Vehicle.Brand} {order.Vehicle.ModelName}" : "Xe máy",
            VehicleTypeName = order.Vehicle?.VehicleType?.Name ?? "Xe máy",
            VehicleImageUrl = order.Vehicle is not null ? VehicleImageCatalog.ResolveImageUrl(order.Vehicle.ImageUrl, order.Vehicle.VehicleType?.Name, order.Vehicle.Brand, order.Vehicle.ModelName, order.Vehicle.Color) : null,
            VehicleColor = order.Vehicle?.Color ?? string.Empty,
            ManufactureYear = order.Vehicle?.ManufactureYear ?? 0,
            DisplayLicensePlate = LicensePlateMasker.Mask(order.Vehicle?.LicensePlate, canViewFullPlate),
            IsPlateMasked = !canViewFullPlate,
            PickupExpectedAt = order.PickupExpectedAt,
            ReturnExpectedAt = order.ReturnExpectedAt,
            PickupActualAt = order.PickupActualAt,
            ReturnActualAt = order.ReturnActualAt,
            RentalDays = order.RentalDays,
            UnitPriceSnapshot = order.UnitPriceSnapshot,
            ExpectedRentalAmount = order.ExpectedRentalAmount,
            RequiredDeposit = order.RequiredDeposit,
            Status = order.Status,
            CancelSubType = order.CancelSubType,
            CustomerNote = order.CustomerNote,
            RejectOrCancelReason = order.RejectOrCancelReason,
            CreatedAt = order.CreatedAt,
            BookingJustCreated = bookingJustCreated,
            IsWithin24HoursBeforePickup = (order.PickupExpectedAt - VietnamTime.Now).TotalHours < 24,
            LatestCancelRequest = order.CancelRequests
                .OrderByDescending(c => c.RequestedAt)
                .FirstOrDefault(),
            PickupHandover = order.HandoverRecords
                .FirstOrDefault(h => h.HandoverType == HandoverType.Pickup),
            ReturnHandover = order.HandoverRecords
                .FirstOrDefault(h => h.HandoverType == HandoverType.Return),
            FinancialSummary = financialSummary,
            StatusHistories = order.StatusHistories
                .OrderByDescending(h => h.ChangedAt)
                .ThenByDescending(h => h.Id)
                .ToList()
        };

        return ServiceResult<MyOrderDetailVm>.Ok(vm);
    }

    public async Task<ServiceResult> SelfCancelPendingAsync(int orderId, int userId)
    {
        var order = await _db.RentalOrders.FirstOrDefaultAsync(o => o.Id == orderId);
        if (order is null)
        {
            return ServiceResult.Fail("Không tìm thấy đơn thuê.", "NOT_FOUND");
        }

        if (order.UserId != userId)
        {
            return ServiceResult.Fail("Bạn không có quyền hủy đơn thuê của khách hàng khác.", "FORBIDDEN");
        }

        if (order.Status != RentalOrderStatus.Pending)
        {
            return ServiceResult.Fail("Chỉ đơn đang ở trạng thái Chờ xác nhận mới có thể tự hủy ngay lập tức.", "INVALID_STATUS");
        }

        var now = VietnamTime.Now;
        var reason = Truncate("Khách hàng chủ động hủy đơn khi đang chờ xác nhận (Miễn phí 0đ).", 500);

        order.Status = RentalOrderStatus.Cancelled;
        order.CancelSubType = CancelSubType.CustomerSelfCancelled;
        order.RejectOrCancelReason = reason;

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            RentalOrderId = order.Id,
            OldStatus = RentalOrderStatus.Pending,
            NewStatus = RentalOrderStatus.Cancelled,
            ChangedByUserId = userId,
            Note = reason,
            ChangedAt = now
        });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đã hủy đơn {order.OrderCode} thành công (Miễn phí 0đ).");
    }

    public async Task<ServiceResult> SubmitCancelRequestAsync(int orderId, int userId, string reason)
    {
        var order = await _db.RentalOrders
            .Include(o => o.CancelRequests)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order is null)
        {
            return ServiceResult.Fail("Không tìm thấy đơn thuê.", "NOT_FOUND");
        }

        if (order.UserId != userId)
        {
            return ServiceResult.Fail("Bạn không có quyền gửi yêu cầu hủy cho đơn thuê của người khác.", "FORBIDDEN");
        }

        if (order.Status != RentalOrderStatus.Confirmed)
        {
            return ServiceResult.Fail("Chỉ đơn ở trạng thái Đã xác nhận mới cần gửi yêu cầu hủy để cửa hàng duyệt.", "INVALID_STATUS");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return ServiceResult.Fail("Vui lòng nhập lý do xin hủy đơn thuê.", "REASON_REQUIRED");
        }

        if (order.CancelRequests.Any(c => c.Status == CancelRequestStatus.Pending))
        {
            return ServiceResult.Fail("Đơn thuê này đã có một yêu cầu hủy đang chờ Quản trị viên xử lý.", "DUPLICATE_CANCEL_REQUEST");
        }

        var now = VietnamTime.Now;
        bool isWithin24Hours = (order.PickupExpectedAt - now).TotalHours < 24;

        var cancelRequest = new CancelRequest
        {
            RentalOrderId = order.Id,
            Reason = Truncate(reason, 500),
            Status = CancelRequestStatus.Pending,
            IsWithin24Hours = isWithin24Hours,
            RequestedAt = now
        };

        _db.CancelRequests.Add(cancelRequest);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"Đã gửi yêu cầu hủy cho đơn {order.OrderCode}. Cửa hàng sẽ phản hồi sớm nhất.");
    }

    public async Task<AdminOrderListResultVm> GetAdminOrdersAsync(AdminOrderFilterVm filter)
    {
        int autoExpiredCount = await ExpireOverduePendingOrdersAsync();
        var now = VietnamTime.Now;
        var noShowThreshold = now.AddHours(-_policy.NoShowGraceHours);

        int page = Math.Max(1, filter.Page);
        int pageSize = Math.Clamp(filter.PageSize, 5, 50);

        int pendingCount = await _db.RentalOrders.CountAsync(o => o.Status == RentalOrderStatus.Pending);
        int confirmedCount = await _db.RentalOrders.CountAsync(o => o.Status == RentalOrderStatus.Confirmed);
        int inProgressCount = await _db.RentalOrders.CountAsync(o => o.Status == RentalOrderStatus.InProgress);
        int completedCount = await _db.RentalOrders.CountAsync(o => o.Status == RentalOrderStatus.Completed);
        int cancelledOrRejectedCount = await _db.RentalOrders.CountAsync(o =>
            o.Status == RentalOrderStatus.Cancelled || o.Status == RentalOrderStatus.Rejected);
        int pendingCancelRequestCount = await _db.CancelRequests.CountAsync(c =>
            c.Status == CancelRequestStatus.Pending && c.RentalOrder!.Status == RentalOrderStatus.Confirmed);

        var overdueNoShowEntities = await _db.RentalOrders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Vehicle)
            .Include(o => o.CancelRequests)
            .Where(o => o.Status == RentalOrderStatus.Confirmed && o.PickupExpectedAt <= noShowThreshold)
            .OrderBy(o => o.PickupExpectedAt)
            .ToListAsync();

        var overdueNoShowOrders = overdueNoShowEntities
            .Select(o => MapAdminOrderListItem(o, now))
            .ToList();

        var query = _db.RentalOrders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Vehicle)
            .Include(o => o.CancelRequests)
            .AsQueryable();

        if (filter.OnlyNoShowOverdue)
        {
            query = query.Where(o => o.Status == RentalOrderStatus.Confirmed && o.PickupExpectedAt <= noShowThreshold);
        }
        else if (filter.Status.HasValue)
        {
            query = query.Where(o => o.Status == filter.Status.Value);
        }

        if (filter.VehicleId.HasValue && filter.VehicleId.Value > 0)
        {
            query = query.Where(o => o.VehicleId == filter.VehicleId.Value);
        }

        if (filter.FromDate.HasValue)
        {
            var from = filter.FromDate.Value.Date;
            query = query.Where(o => o.PickupExpectedAt >= from);
        }

        if (filter.ToDate.HasValue)
        {
            var toExclusive = filter.ToDate.Value.Date.AddDays(1);
            query = query.Where(o => o.PickupExpectedAt < toExclusive);
        }

        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var kw = filter.Keyword.Trim();
            query = query.Where(o =>
                o.OrderCode.Contains(kw) ||
                (o.User != null && (o.User.FullName.Contains(kw) || o.User.PhoneNumber.Contains(kw))) ||
                (o.Vehicle != null && (o.Vehicle.LicensePlate.Contains(kw) || o.Vehicle.ModelName.Contains(kw))));
        }

        int totalItems = await query.CountAsync();
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)pageSize));
        if (page > totalPages)
        {
            page = totalPages;
        }

        var entities = await query
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var vehicles = await _db.Vehicles
            .AsNoTracking()
            .OrderBy(v => v.Brand)
            .ThenBy(v => v.ModelName)
            .Select(v => new AdminOrderVehicleOptionVm
            {
                Id = v.Id,
                Label = $"{v.LicensePlate} – {v.Brand} {v.ModelName}"
            })
            .ToListAsync();

        filter.Page = page;
        filter.PageSize = pageSize;

        return new AdminOrderListResultVm
        {
            Filter = filter,
            Items = entities.Select(o => MapAdminOrderListItem(o, now)).ToList(),
            OverdueNoShowOrders = overdueNoShowOrders,
            Vehicles = vehicles,
            TotalItems = totalItems,
            TotalPages = totalPages,
            PendingCount = pendingCount,
            ConfirmedCount = confirmedCount,
            InProgressCount = inProgressCount,
            CompletedCount = completedCount,
            CancelledOrRejectedCount = cancelledOrRejectedCount,
            PendingCancelRequestCount = pendingCancelRequestCount,
            AutoExpiredCount = autoExpiredCount
        };
    }

    public async Task<AdminOrderDetailVm?> GetAdminOrderDetailAsync(int orderId)
    {
        await ExpireOverduePendingOrdersAsync();

        var order = await _db.RentalOrders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Vehicle)
                .ThenInclude(v => v!.VehicleType)
            .Include(o => o.CancelRequests)
                .ThenInclude(c => c.ProcessedByAdmin)
            .Include(o => o.HandoverRecords)
                .ThenInclude(h => h.Admin)
            .Include(o => o.StatusHistories)
                .ThenInclude(h => h.ChangedByUser)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order is null)
        {
            return null;
        }

        var now = VietnamTime.Now;
        var defaultReturnAt = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Unspecified);

        var financialSummary = await _paymentService.GetOrderFinancialSummaryAsync(order.Id);
        var initialSettlementPreview = await _paymentService.PreviewSettlementAsync(
            order.Id,
            defaultReturnAt,
            damageOrOtherFee: 0m,
            useDepositOffset: true);

        return new AdminOrderDetailVm
        {
            Order = order,
            FinancialSummary = financialSummary,
            PendingCancelRequest = order.CancelRequests
                .FirstOrDefault(c => c.Status == CancelRequestStatus.Pending),
            CancelRequests = order.CancelRequests
                .OrderByDescending(c => c.RequestedAt)
                .ToList(),
            PickupHandover = order.HandoverRecords
                .FirstOrDefault(h => h.HandoverType == HandoverType.Pickup),
            ReturnHandover = order.HandoverRecords
                .FirstOrDefault(h => h.HandoverType == HandoverType.Return),
            StatusHistories = order.StatusHistories
                .OrderByDescending(h => h.ChangedAt)
                .ThenByDescending(h => h.Id)
                .ToList(),
            IsNoShowOverdue = order.Status == RentalOrderStatus.Confirmed
                              && now >= order.PickupExpectedAt.AddHours(_policy.NoShowGraceHours),
            NoShowGraceHours = _policy.NoShowGraceHours,
            PickupForm = new HandoverPickupVm
            {
                HandoverAt = defaultReturnAt,
                DepositCollected = order.RequiredDeposit,
                PrepaidRentalAmount = 0m,
                PaymentMethod = PaymentMethod.Cash
            },
            ReturnForm = new HandoverReturnVm
            {
                ReturnActualAt = defaultReturnAt,
                FinalLateFee = initialSettlementPreview.SuggestedLateFee,
                DamageOrOtherFee = 0m,
                UseDepositOffset = true,
                CashPaymentMethod = PaymentMethod.Cash,
                ConfirmIrreversible = false
            },
            InitialSettlementPreview = initialSettlementPreview,
            AddPaymentForm = new CreatePaymentVm
            {
                PaymentType = PaymentType.RentalFee,
                PaymentMethod = PaymentMethod.Cash
            }
        };
    }

    public async Task<ServiceResult> ConfirmOrderAsync(int orderId, int adminId)
    {
        bool isRelational = _db.Database.IsRelational();
        await using IDbContextTransaction? tx = isRelational
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : null;

        try
        {
            var order = await OrderMutationLock.Query(_db, orderId).FirstOrDefaultAsync();
            if (order is null)
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Không tìm thấy đơn thuê cần xác nhận.", "NOT_FOUND");
            }

            if (isRelational)
            {
                await _db.Entry(order).ReloadAsync();
            }

            if (order.Status != RentalOrderStatus.Pending)
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Chỉ đơn đang ở trạng thái Chờ xác nhận mới có thể xác nhận giữ xe.", "INVALID_STATUS");
            }

            var syncNow = VietnamTime.Now;
            if (order.PickupExpectedAt < syncNow)
            {
                const string reason = "Đơn tự động đóng do quá thời gian nhận xe dự kiến mà chưa được xác nhận.";
                order.Status = RentalOrderStatus.Cancelled;
                order.CancelSubType = CancelSubType.ExpiredPending;
                order.RejectOrCancelReason = reason;
                order.HasUnreadCustomerUpdate = true;
                _db.OrderStatusHistories.Add(new OrderStatusHistory
                {
                    RentalOrderId = order.Id,
                    OldStatus = RentalOrderStatus.Pending,
                    NewStatus = RentalOrderStatus.Cancelled,
                    ChangedByUserId = null,
                    Note = reason,
                    ChangedAt = syncNow
                });
                await _db.SaveChangesAsync();
                if (tx is not null) await tx.CommitAsync();
                return ServiceResult.Fail("Đơn đã quá giờ nhận xe nên được tự động đóng; không thể xác nhận giữ xe.", "ORDER_EXPIRED");
            }

            if (isRelational)
            {
                // Khóa dòng ngay trên bảng Vehicles trong giao dịch Serializable để tuần tự hóa 2 Admin cùng xác nhận 1 xe và làm nhảy RowVersion
                int affected = await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Vehicles SET LastScheduleSyncAt = {syncNow} WHERE Id = {order.VehicleId} AND Status = {(int)VehicleStatus.Available}");

                if (affected == 0)
                {
                    await SafeRollbackAsync(tx);
                    _db.ChangeTracker.Clear();
                    return ServiceResult.Fail(
                        "Không thể xác nhận: Xe hiện không ở trạng thái Sẵn sàng cho thuê (đang bảo trì hoặc ngừng hoạt động).",
                        "VEHICLE_NOT_AVAILABLE");
                }
            }
            else
            {
                var vehicle = await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == order.VehicleId);
                if (vehicle is null || vehicle.Status != VehicleStatus.Available)
                {
                    return ServiceResult.Fail(
                        "Không thể xác nhận: Xe hiện không ở trạng thái Sẵn sàng cho thuê (đang bảo trì hoặc ngừng hoạt động).",
                        "VEHICLE_NOT_AVAILABLE");
                }

                vehicle.LastScheduleSyncAt = syncNow;
            }

            // Kiểm tra giao khoảng nửa mở [Start, End) với mọi đơn Confirmed / InProgress khác trên cùng xe
            var conflictOrder = await _db.RentalOrders
                .AsNoTracking()
                .Where(o => o.Id != order.Id
                         && o.VehicleId == order.VehicleId
                         && (o.Status == RentalOrderStatus.Confirmed || o.Status == RentalOrderStatus.InProgress)
                         && o.PickupExpectedAt < order.ReturnExpectedAt
                         && o.ReturnExpectedAt > order.PickupExpectedAt)
                .OrderBy(o => o.PickupExpectedAt)
                .FirstOrDefaultAsync();

            if (conflictOrder is not null)
            {
                await SafeRollbackAsync(tx);
                _db.ChangeTracker.Clear();
                return ServiceResult.Fail(
                    $"Không thể xác nhận: Xe vừa được giữ lịch bởi đơn {conflictOrder.OrderCode} ({conflictOrder.PickupExpectedAt:HH:mm dd/MM} – {conflictOrder.ReturnExpectedAt:HH:mm dd/MM}).",
                    "SCHEDULE_CONFLICT");
            }

            order.Status = RentalOrderStatus.Confirmed;
            order.HasUnreadCustomerUpdate = true;

            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                RentalOrderId = order.Id,
                OldStatus = RentalOrderStatus.Pending,
                NewStatus = RentalOrderStatus.Confirmed,
                ChangedByUserId = adminId,
                Note = Truncate("Quản trị viên đã xác nhận đơn và khóa lịch giữ xe.", 500),
                ChangedAt = syncNow
            });

            await _db.SaveChangesAsync();

            if (tx is not null)
            {
                await tx.CommitAsync();
            }

            return ServiceResult.Ok($"Đã xác nhận đơn {order.OrderCode} và khóa lịch giữ xe thành công.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await SafeRollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return ServiceResult.Fail(
                "Xung đột đồng thời: Một quản trị viên khác vừa thao tác khóa lịch chiếc xe này cùng thời điểm. Vui lòng tải lại đơn để kiểm tra!",
                "CONCURRENCY_CONFLICT");
        }
        catch (SqlException ex) when (ex.Number is 1205 or 50001 or 2601 or 2627)
        {
            await SafeRollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return ServiceResult.Fail(
                "Xung đột đồng thời: Một quản trị viên khác vừa thao tác khóa lịch chiếc xe này cùng thời điểm. Vui lòng tải lại đơn để kiểm tra!",
                "CONCURRENCY_CONFLICT");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sqlEx && (sqlEx.Number is 1205 or 50001 or 2601 or 2627))
        {
            await SafeRollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return ServiceResult.Fail(
                "Xung đột đồng thời: Một quản trị viên khác vừa thao tác khóa lịch chiếc xe này cùng thời điểm. Vui lòng tải lại đơn để kiểm tra!",
                "CONCURRENCY_CONFLICT");
        }
    }

    public async Task<ServiceResult> RejectOrderAsync(int orderId, int adminId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return ServiceResult.Fail("Vui lòng nhập lý do từ chối đơn thuê.", "REASON_REQUIRED");
        }

        var order = await _db.RentalOrders.FirstOrDefaultAsync(o => o.Id == orderId);
        if (order is null)
        {
            return ServiceResult.Fail("Không tìm thấy đơn thuê.", "NOT_FOUND");
        }

        if (order.Status != RentalOrderStatus.Pending)
        {
            return ServiceResult.Fail("Chỉ đơn đang ở trạng thái Chờ xác nhận mới có thể từ chối.", "INVALID_STATUS");
        }

        var now = VietnamTime.Now;
        var trimmedReason = Truncate(reason, 500);

        order.Status = RentalOrderStatus.Rejected;
        order.RejectOrCancelReason = trimmedReason;
        order.HasUnreadCustomerUpdate = true;

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            RentalOrderId = order.Id,
            OldStatus = RentalOrderStatus.Pending,
            NewStatus = RentalOrderStatus.Rejected,
            ChangedByUserId = adminId,
            Note = Truncate($"Từ chối đơn: {trimmedReason}", 500),
            ChangedAt = now
        });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đã từ chối đơn thuê {order.OrderCode}.");
    }

    public async Task<ServiceResult> ProcessCancelRequestAsync(int orderId, int adminId, bool approve, string? adminNote)
    {
        var order = await _db.RentalOrders
            .Include(o => o.User)
            .Include(o => o.CancelRequests)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order is null)
        {
            return ServiceResult.Fail("Không tìm thấy đơn thuê.", "NOT_FOUND");
        }

        if (order.Status != RentalOrderStatus.Confirmed)
        {
            return ServiceResult.Fail("Chỉ đơn ở trạng thái Đã xác nhận mới xử lý yêu cầu hủy.", "INVALID_STATUS");
        }

        var cancelReq = order.CancelRequests.FirstOrDefault(c => c.Status == CancelRequestStatus.Pending);
        if (cancelReq is null)
        {
            return ServiceResult.Fail("Không có yêu cầu hủy nào đang chờ xử lý trên đơn này.", "CANCEL_REQUEST_NOT_FOUND");
        }

        var now = VietnamTime.Now;
        var trimmedNote = TruncateOrNull(adminNote, 500);

        cancelReq.ProcessedAt = now;
        cancelReq.ProcessedByAdminId = adminId;
        cancelReq.AdminResponseNote = trimmedNote;

        if (approve)
        {
            cancelReq.Status = CancelRequestStatus.Approved;
            order.Status = RentalOrderStatus.Cancelled;
            order.CancelSubType = CancelSubType.ApprovedCancelRequest;
            order.HasUnreadCustomerUpdate = true;
            order.RejectOrCancelReason = Truncate(
                trimmedNote ?? $"Đồng ý yêu cầu hủy của khách (Miễn phí 0đ): {cancelReq.Reason}",
                500);

            if (cancelReq.IsWithin24Hours && order.User is not null)
            {
                order.User.LateCancelOrNoShowCount += 1;
            }

            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                RentalOrderId = order.Id,
                OldStatus = RentalOrderStatus.Confirmed,
                NewStatus = RentalOrderStatus.Cancelled,
                ChangedByUserId = adminId,
                Note = Truncate(
                    cancelReq.IsWithin24Hours
                        ? $"Duyệt yêu cầu hủy sát giờ (<24h, cộng +1 cảnh báo hồ sơ): {order.RejectOrCancelReason}"
                        : $"Duyệt yêu cầu hủy của khách (Miễn phí 0đ): {order.RejectOrCancelReason}",
                    500),
                ChangedAt = now
            });

            await _db.SaveChangesAsync();
            return ServiceResult.Ok($"Đã chấp thuận hủy đơn {order.OrderCode} (Miễn phí 0đ) và giải phóng lịch xe ngay lập tức.");
        }
        else
        {
            cancelReq.Status = CancelRequestStatus.Rejected;
            order.HasUnreadCustomerUpdate = true;

            await _db.SaveChangesAsync();
            return ServiceResult.Ok($"Đã từ chối yêu cầu hủy; đơn {order.OrderCode} tiếp tục giữ nguyên trạng thái Đã xác nhận.");
        }
    }

    public async Task<ServiceResult> AdminCancelOrderAsync(int orderId, int adminId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return ServiceResult.Fail("Vui lòng nhập lý do hủy đơn chủ động.", "REASON_REQUIRED");
        }

        var order = await _db.RentalOrders
            .Include(o => o.CancelRequests)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order is null)
        {
            return ServiceResult.Fail("Không tìm thấy đơn thuê.", "NOT_FOUND");
        }

        if (order.Status is not (RentalOrderStatus.Pending or RentalOrderStatus.Confirmed))
        {
            return ServiceResult.Fail("Chỉ có thể hủy chủ động đối với đơn Chờ xác nhận hoặc Đã xác nhận.", "INVALID_STATUS");
        }

        var now = VietnamTime.Now;
        var oldStatus = order.Status;
        var trimmedReason = Truncate(reason, 500);

        order.Status = RentalOrderStatus.Cancelled;
        order.CancelSubType = CancelSubType.AdminCancelled;
        order.HasUnreadCustomerUpdate = true;
        order.RejectOrCancelReason = trimmedReason;

        foreach (var pendingReq in order.CancelRequests.Where(c => c.Status == CancelRequestStatus.Pending))
        {
            pendingReq.Status = CancelRequestStatus.Approved;
            pendingReq.ProcessedAt = now;
            pendingReq.ProcessedByAdminId = adminId;
            pendingReq.AdminResponseNote = Truncate($"Cửa hàng chủ động hủy đơn: {trimmedReason}", 500);
        }

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            RentalOrderId = order.Id,
            OldStatus = oldStatus,
            NewStatus = RentalOrderStatus.Cancelled,
            ChangedByUserId = adminId,
            Note = Truncate($"Cửa hàng chủ động hủy đơn (Miễn phí 0đ): {trimmedReason}", 500),
            ChangedAt = now
        });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đã hủy chủ động đơn {order.OrderCode} (Miễn phí 0đ) và giải phóng lịch xe.");
    }

    public async Task<ServiceResult> MarkNoShowAsync(int orderId, int adminId)
    {
        var order = await _db.RentalOrders
            .Include(o => o.User)
            .Include(o => o.CancelRequests)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order is null)
        {
            return ServiceResult.Fail("Không tìm thấy đơn thuê.", "NOT_FOUND");
        }

        if (order.Status != RentalOrderStatus.Confirmed)
        {
            return ServiceResult.Fail("Chỉ đơn ở trạng thái Đã xác nhận mới có thể đánh dấu Không đến nhận xe (No-show).", "INVALID_STATUS");
        }

        var now = VietnamTime.Now;
        var minNoShowTime = order.PickupExpectedAt.AddHours(_policy.NoShowGraceHours);
        if (now < minNoShowTime)
        {
            return ServiceResult.Fail(
                $"Chưa đủ thời gian đánh dấu No-show. Đơn chỉ được phép hủy No-show sau {minNoShowTime:HH:mm dd/MM/yyyy} ({_policy.NoShowGraceHours} giờ sau giờ hẹn nhận).",
                "NOT_YET_NOSHOW");
        }

        var reason = Truncate(
            $"Khách hàng không đến nhận xe quá {_policy.NoShowGraceHours} giờ sau giờ hẹn ({order.PickupExpectedAt:HH:mm dd/MM/yyyy}).",
            500);

        order.Status = RentalOrderStatus.Cancelled;
        order.CancelSubType = CancelSubType.NoShow;
        order.HasUnreadCustomerUpdate = true;
        order.RejectOrCancelReason = reason;

        if (order.User is not null)
        {
            order.User.LateCancelOrNoShowCount += 1;
        }

        foreach (var pendingReq in order.CancelRequests.Where(c => c.Status == CancelRequestStatus.Pending))
        {
            pendingReq.Status = CancelRequestStatus.Rejected;
            pendingReq.ProcessedAt = now;
            pendingReq.ProcessedByAdminId = adminId;
            pendingReq.AdminResponseNote = Truncate("Đơn đã bị đóng diện Không đến nhận xe (No-show).", 500);
        }

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            RentalOrderId = order.Id,
            OldStatus = RentalOrderStatus.Confirmed,
            NewStatus = RentalOrderStatus.Cancelled,
            ChangedByUserId = adminId,
            Note = reason,
            ChangedAt = now
        });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đã hủy đơn {order.OrderCode} diện Không đến nhận xe (No-show), cộng +1 cảnh báo hồ sơ khách và mở lịch xe.");
    }

    public async Task<ServiceResult> RecordPickupAsync(int orderId, int adminId, HandoverPickupVm model)
    {
        if (string.IsNullOrWhiteSpace(model.VehicleCondition))
        {
            return ServiceResult.Fail("Vui lòng ghi nhận tình trạng xe khi bàn giao.", "CONDITION_REQUIRED");
        }

        if (model.OdometerKm is < 0)
        {
            return ServiceResult.Fail("Số công-tơ-mét (Km) không được âm.", "INVALID_ODOMETER");
        }

        if (model.DepositCollected <= 0)
        {
            return ServiceResult.Fail("Số tiền cọc thu tại quầy phải lớn hơn 0.", "INVALID_DEPOSIT");
        }

        if (model.PrepaidRentalAmount < 0)
        {
            return ServiceResult.Fail("Tiền thuê thu trước không được âm.", "INVALID_PREPAID");
        }

        if (model.PaymentMethod == PaymentMethod.DepositOffset)
        {
            return ServiceResult.Fail("Khi giao xe chỉ áp dụng thu Tiền mặt hoặc Chuyển khoản tại quầy.", "INVALID_PAYMENT_METHOD");
        }

        bool isRelational = _db.Database.IsRelational();
        await using IDbContextTransaction? tx = isRelational
            ? await _db.Database.BeginTransactionAsync()
            : null;

        try
        {
            var order = await OrderMutationLock.Query(_db, orderId)
                .Include(o => o.HandoverRecords)
                .FirstOrDefaultAsync();

            if (order is null)
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Không tìm thấy đơn thuê.", "NOT_FOUND");
            }

            if (isRelational)
            {
                await _db.Entry(order).ReloadAsync();
            }

            if (order.Status != RentalOrderStatus.Confirmed)
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Chỉ đơn ở trạng thái Đã xác nhận mới có thể lập biên bản giao xe.", "INVALID_STATUS");
            }

            if (order.HandoverRecords.Any(h => h.HandoverType == HandoverType.Pickup))
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Đơn thuê này đã tồn tại biên bản giao xe.", "ALREADY_PICKED_UP");
            }

            var now = VietnamTime.Now;
            var handoverAt = model.HandoverAt == default
                ? now
                : DateTime.SpecifyKind(model.HandoverAt, DateTimeKind.Unspecified);

            if (handoverAt < AtMinutePrecision(order.CreatedAt))
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Giờ giao xe không được trước thời điểm tạo đơn.", "INVALID_HANDOVER_TIME");
            }

            // Keep vehicle status stable until the handover has committed.
            var vehicleQuery = _db.Database.IsSqlServer()
                ? _db.Vehicles.FromSqlInterpolated($"SELECT * FROM [Vehicles] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {order.VehicleId}")
                : _db.Vehicles.Where(v => v.Id == order.VehicleId);
            var vehicle = await vehicleQuery.AsNoTracking().FirstOrDefaultAsync();
            if (vehicle is null || vehicle.Status != VehicleStatus.Available)
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Không thể giao xe đang bảo trì hoặc ngừng cho thuê. Vui lòng xử lý trạng thái xe trước khi bàn giao.", "VEHICLE_NOT_AVAILABLE");
            }

            if (await _db.RentalOrders.AnyAsync(other => other.VehicleId == order.VehicleId
                && other.Id != order.Id && other.Status == RentalOrderStatus.InProgress))
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Xe chưa được trả từ đơn thuê trước. Hãy hoàn tất nhận trả trước khi giao xe.", "VEHICLE_STILL_ON_RENT");
            }

            var handover = new HandoverRecord
            {
                RentalOrderId = order.Id,
                HandoverType = HandoverType.Pickup,
                HandoverAt = handoverAt,
                OdometerKm = model.OdometerKm,
                FuelLevel = TruncateOrNull(model.FuelLevel, 50),
                VehicleCondition = Truncate(model.VehicleCondition, 500),
                Note = TruncateOrNull(model.Note, 500),
                AdminId = adminId
            };
            _db.HandoverRecords.Add(handover);

            _db.Payments.Add(new Payment
            {
                RentalOrderId = order.Id,
                PaymentType = PaymentType.Deposit,
                Amount = model.DepositCollected,
                PaymentMethod = model.PaymentMethod,
                PaidAt = now,
                Note = Truncate("Thu tiền đặt cọc giữ hộ khi bàn giao xe tại quầy.", 500),
                RecordedByAdminId = adminId
            });

            if (model.PrepaidRentalAmount > 0)
            {
                _db.Payments.Add(new Payment
                {
                    RentalOrderId = order.Id,
                    PaymentType = PaymentType.RentalFee,
                    Amount = model.PrepaidRentalAmount,
                    PaymentMethod = model.PaymentMethod,
                    PaidAt = now,
                    Note = Truncate("Thu trước tiền thuê xe khi bàn giao xe.", 500),
                    RecordedByAdminId = adminId
                });
            }

            order.PickupActualAt = handoverAt;
            order.Status = RentalOrderStatus.InProgress;
            order.HasUnreadCustomerUpdate = true;

            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                RentalOrderId = order.Id,
                OldStatus = RentalOrderStatus.Confirmed,
                NewStatus = RentalOrderStatus.InProgress,
                ChangedByUserId = adminId,
                Note = Truncate($"Đã bàn giao xe tại quầy và thu cọc {model.DepositCollected:N0} đ.", 500),
                ChangedAt = now
            });

            await _db.SaveChangesAsync();
            if (tx is not null)
            {
                await tx.CommitAsync();
            }

            return ServiceResult.Ok($"Đã lập biên bản giao xe và chuyển đơn {order.OrderCode} sang trạng thái Đang thuê.");
        }
        catch (SqlException ex) when (ex.Number == 1205)
        {
            await SafeRollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return ServiceResult.Fail("Đơn đang được xử lý ở phiên khác. Vui lòng tải lại trang và kiểm tra trước khi thử lại.", "CONCURRENCY_CONFLICT");
        }
        catch (DbUpdateConcurrencyException)
        {
            await SafeRollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return ServiceResult.Fail(
                "Xung đột thao tác đồng thời: Đơn thuê vừa được cập nhật bởi quản trị viên khác. Vui lòng tải lại trang!",
                "CONCURRENCY_CONFLICT");
        }
        catch (DbUpdateException)
        {
            await SafeRollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return ServiceResult.Fail(
                "Không thể lưu biên bản giao xe do xung đột dữ liệu đồng thời. Vui lòng tải lại đơn để kiểm tra!",
                "CONCURRENCY_CONFLICT");
        }
    }

    public async Task<ServiceResult> RecordReturnAndSettleAsync(int orderId, int adminId, HandoverReturnVm model)
    {
        if (!model.ConfirmIrreversible)
        {
            return ServiceResult.Fail(
                "Vui lòng tích chọn ô xác nhận đã đối chiếu thực tế tiền mặt/cọc trước khi chốt quyết toán hoàn tất đơn.",
                "CONFIRMATION_REQUIRED");
        }

        if (string.IsNullOrWhiteSpace(model.VehicleCondition))
        {
            return ServiceResult.Fail("Vui lòng ghi nhận tình trạng xe khi nhận trả.", "CONDITION_REQUIRED");
        }

        if (model.OdometerKm is < 0)
        {
            return ServiceResult.Fail("Số công-tơ-mét (Km) không được âm.", "INVALID_ODOMETER");
        }

        if (model.FinalLateFee < 0 || model.DamageOrOtherFee < 0)
        {
            return ServiceResult.Fail("Các khoản phí phát sinh không được nhỏ hơn 0.", "INVALID_FEE");
        }

        var cashMethod = model.CashPaymentMethod == PaymentMethod.DepositOffset
            ? PaymentMethod.Cash
            : model.CashPaymentMethod;

        bool isRelational = _db.Database.IsRelational();
        await using IDbContextTransaction? tx = isRelational
            ? await _db.Database.BeginTransactionAsync()
            : null;

        try
        {
            var order = await OrderMutationLock.Query(_db, orderId)
                .Include(o => o.HandoverRecords)
                .FirstOrDefaultAsync();

            if (order is null)
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Không tìm thấy đơn thuê.", "NOT_FOUND");
            }

            if (isRelational)
            {
                await _db.Entry(order).ReloadAsync();
            }

            if (order.Status != RentalOrderStatus.InProgress)
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Chỉ đơn đang ở trạng thái Đang thuê mới có thể nhận trả xe và quyết toán.", "INVALID_STATUS");
            }

            if (order.HandoverRecords.Any(h => h.HandoverType == HandoverType.Return))
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Đơn thuê này đã có biên bản nhận trả xe.", "ALREADY_RETURNED");
            }

            var now = VietnamTime.Now;
            var returnActualAt = model.ReturnActualAt == default
                ? now
                : DateTime.SpecifyKind(model.ReturnActualAt, DateTimeKind.Unspecified);

            var pickupActualAt = order.PickupActualAt
                ?? order.HandoverRecords.FirstOrDefault(h => h.HandoverType == HandoverType.Pickup)?.HandoverAt;
            if (!pickupActualAt.HasValue || returnActualAt < AtMinutePrecision(pickupActualAt.Value))
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Giờ trả xe không được trước giờ giao xe thực tế; đơn phải có thông tin giao xe hợp lệ.", "INVALID_RETURN_TIME");
            }

            decimal suggestedLateFee = RentalPriceCalculator.CalculateSuggestedLateFee(
                order.ReturnExpectedAt,
                returnActualAt,
                order.UnitPriceSnapshot,
                _policy.LateReturnGraceMinutes);

            decimal lateFee = Math.Max(0m, model.FinalLateFee);
            if (lateFee != suggestedLateFee && string.IsNullOrWhiteSpace(model.AdjustmentNote))
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail(
                    $"Khi điều chỉnh phí trả trễ ({lateFee:N0} đ) khác mức gợi ý ({suggestedLateFee:N0} đ), bắt buộc phải ghi rõ lý do điều chỉnh.",
                    "ADJUSTMENT_NOTE_REQUIRED");
            }

            decimal damageFee = Math.Max(0m, model.DamageOrOtherFee);
            var summary = await _paymentService.GetOrderFinancialSummaryAsync(order.Id);

            if (summary.DepositHeld < 0m)
            {
                await SafeRollbackAsync(tx);
                return ServiceResult.Fail("Sổ tiền cọc có số dư âm. Vui lòng đối soát trước khi chốt quyết toán.", "INVALID_DEPOSIT_BALANCE");
            }

            decimal alreadyPaidRental = summary.RentalFeeCollected;
            decimal depositAvailable = summary.DepositHeld;
            decimal remainingRental = Math.Max(0m, order.ExpectedRentalAmount - alreadyPaidRental);

            // 1. Lưu Biên bản nhận trả xe
            _db.HandoverRecords.Add(new HandoverRecord
            {
                RentalOrderId = order.Id,
                HandoverType = HandoverType.Return,
                HandoverAt = returnActualAt,
                OdometerKm = model.OdometerKm,
                FuelLevel = TruncateOrNull(model.FuelLevel, 50),
                VehicleCondition = Truncate(model.VehicleCondition, 500),
                Note = TruncateOrNull(model.Note, 500),
                AdminId = adminId
            });

            string lateFeeNote = Truncate(
                string.IsNullOrWhiteSpace(model.AdjustmentNote)
                    ? "Phí trả xe trễ hạn theo chu kỳ 24h (sau 30 phút ân hạn)."
                    : $"Phí trả xe trễ hạn (điều chỉnh: {model.AdjustmentNote.Trim()}).",
                500);

            string damageFeeNote = Truncate(
                string.IsNullOrWhiteSpace(model.DamageNote)
                    ? "Phí hư hỏng / mất phụ kiện hoặc phụ phí khác khi nhận trả xe."
                    : $"Phí hư hỏng / phụ phí khác: {model.DamageNote.Trim()}",
                500);

            // 2. Hạch toán các dòng Payment theo chế độ Cấn trừ tiền cọc (BR-12) hoặc Thu/Hoàn tách rời (TC-22, TC-23)
            if (model.UseDepositOffset)
            {
                decimal depositLeft = depositAvailable;

                // 2a. Ưu tiên cấn trừ vào Tiền thuê còn thiếu trước
                if (remainingRental > 0)
                {
                    decimal rentalByOffset = Math.Min(depositLeft, remainingRental);
                    depositLeft -= rentalByOffset;
                    decimal rentalByCash = remainingRental - rentalByOffset;

                    if (rentalByOffset > 0)
                    {
                        _db.Payments.Add(new Payment
                        {
                            RentalOrderId = order.Id,
                            PaymentType = PaymentType.RentalFee,
                            Amount = rentalByOffset,
                            PaymentMethod = PaymentMethod.DepositOffset,
                            PaidAt = now,
                            Note = Truncate("Cấn trừ tiền thuê xe từ tiền đặt cọc đang giữ.", 500),
                            RecordedByAdminId = adminId
                        });
                    }

                    if (rentalByCash > 0)
                    {
                        _db.Payments.Add(new Payment
                        {
                            RentalOrderId = order.Id,
                            PaymentType = PaymentType.RentalFee,
                            Amount = rentalByCash,
                            PaymentMethod = cashMethod,
                            PaidAt = now,
                            Note = Truncate("Thu thêm tiền thuê xe vượt mức cọc tại quầy.", 500),
                            RecordedByAdminId = adminId
                        });
                    }
                }

                // 2b. Cấn trừ tiếp sang Phí trả trễ (LateFee)
                if (lateFee > 0)
                {
                    decimal lateByOffset = Math.Min(depositLeft, lateFee);
                    depositLeft -= lateByOffset;
                    decimal lateByCash = lateFee - lateByOffset;

                    if (lateByOffset > 0)
                    {
                        _db.Payments.Add(new Payment
                        {
                            RentalOrderId = order.Id,
                            PaymentType = PaymentType.Surcharge,
                            SurchargeCategory = SurchargeCategory.LateFee,
                            Amount = lateByOffset,
                            PaymentMethod = PaymentMethod.DepositOffset,
                            PaidAt = now,
                            Note = lateFeeNote,
                            RecordedByAdminId = adminId
                        });
                    }

                    if (lateByCash > 0)
                    {
                        _db.Payments.Add(new Payment
                        {
                            RentalOrderId = order.Id,
                            PaymentType = PaymentType.Surcharge,
                            SurchargeCategory = SurchargeCategory.LateFee,
                            Amount = lateByCash,
                            PaymentMethod = cashMethod,
                            PaidAt = now,
                            Note = lateFeeNote,
                            RecordedByAdminId = adminId
                        });
                    }
                }

                // 2c. Cấn trừ tiếp sang Phí hư hỏng / phụ kiện (DamageOrLoss)
                if (damageFee > 0)
                {
                    decimal damageByOffset = Math.Min(depositLeft, damageFee);
                    depositLeft -= damageByOffset;
                    decimal damageByCash = damageFee - damageByOffset;

                    if (damageByOffset > 0)
                    {
                        _db.Payments.Add(new Payment
                        {
                            RentalOrderId = order.Id,
                            PaymentType = PaymentType.Surcharge,
                            SurchargeCategory = SurchargeCategory.DamageOrLoss,
                            Amount = damageByOffset,
                            PaymentMethod = PaymentMethod.DepositOffset,
                            PaidAt = now,
                            Note = damageFeeNote,
                            RecordedByAdminId = adminId
                        });
                    }

                    if (damageByCash > 0)
                    {
                        _db.Payments.Add(new Payment
                        {
                            RentalOrderId = order.Id,
                            PaymentType = PaymentType.Surcharge,
                            SurchargeCategory = SurchargeCategory.DamageOrLoss,
                            Amount = damageByCash,
                            PaymentMethod = cashMethod,
                            PaidAt = now,
                            Note = damageFeeNote,
                            RecordedByAdminId = adminId
                        });
                    }
                }

                // 2d. Hoàn trả lại tay khách đúng số tiền cọc thực tế còn dư (BR-12)
                if (depositLeft > 0)
                {
                    _db.Payments.Add(new Payment
                    {
                        RentalOrderId = order.Id,
                        PaymentType = PaymentType.DepositRefund,
                        Amount = depositLeft,
                        PaymentMethod = cashMethod,
                        PaidAt = now,
                        Note = Truncate("Hoàn trả phần tiền đặt cọc còn dư cho khách hàng sau khi cấn trừ.", 500),
                        RecordedByAdminId = adminId
                    });
                }
            }
            else
            {
                if (remainingRental > 0)
                {
                    _db.Payments.Add(new Payment
                    {
                        RentalOrderId = order.Id,
                        PaymentType = PaymentType.RentalFee,
                        Amount = remainingRental,
                        PaymentMethod = cashMethod,
                        PaidAt = now,
                        Note = Truncate("Thu tiền thuê xe tại quầy khi trả xe.", 500),
                        RecordedByAdminId = adminId
                    });
                }

                if (lateFee > 0)
                {
                    _db.Payments.Add(new Payment
                    {
                        RentalOrderId = order.Id,
                        PaymentType = PaymentType.Surcharge,
                        SurchargeCategory = SurchargeCategory.LateFee,
                        Amount = lateFee,
                        PaymentMethod = cashMethod,
                        PaidAt = now,
                        Note = lateFeeNote,
                        RecordedByAdminId = adminId
                    });
                }

                if (damageFee > 0)
                {
                    _db.Payments.Add(new Payment
                    {
                        RentalOrderId = order.Id,
                        PaymentType = PaymentType.Surcharge,
                        SurchargeCategory = SurchargeCategory.DamageOrLoss,
                        Amount = damageFee,
                        PaymentMethod = cashMethod,
                        PaidAt = now,
                        Note = damageFeeNote,
                        RecordedByAdminId = adminId
                    });
                }

                if (depositAvailable > 0)
                {
                    _db.Payments.Add(new Payment
                    {
                        RentalOrderId = order.Id,
                        PaymentType = PaymentType.DepositRefund,
                        Amount = depositAvailable,
                        PaymentMethod = cashMethod,
                        PaidAt = now,
                        Note = Truncate("Hoàn trả đầy đủ tiền đặt cọc giữ hộ cho khách hàng.", 500),
                        RecordedByAdminId = adminId
                    });
                }
            }

            order.ReturnActualAt = returnActualAt;
            var shared = await _db.SharedRentalLocations.SingleOrDefaultAsync(location => location.RentalOrderId == order.Id);
            if (shared != null) _db.SharedRentalLocations.Remove(shared);
            var extension = await _db.RentalExtensionRequests.SingleOrDefaultAsync(req => req.RentalOrderId == order.Id && req.State == ExtensionState.Pending);
            if (extension != null) { extension.State = ExtensionState.Declined; extension.ReviewedAt = now; extension.ReviewerId = adminId; }
            order.Status = RentalOrderStatus.Completed;
            order.HasUnreadCustomerUpdate = true;

            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                RentalOrderId = order.Id,
                OldStatus = RentalOrderStatus.InProgress,
                NewStatus = RentalOrderStatus.Completed,
                ChangedByUserId = adminId,
                Note = Truncate(
                    model.UseDepositOffset
                        ? "Hoàn tất nhận trả xe & chốt quyết toán (có áp dụng Cấn trừ tiền cọc)."
                        : "Hoàn tất nhận trả xe & chốt quyết toán thu/hoàn trực tiếp tại quầy.",
                    500),
                ChangedAt = now
            });

            await _db.SaveChangesAsync();
            if (tx is not null)
            {
                await tx.CommitAsync();
            }

            return ServiceResult.Ok($"Đã chốt quyết toán và hoàn tất đơn thuê {order.OrderCode} thành công!");
        }
        catch (SqlException ex) when (ex.Number == 1205)
        {
            await SafeRollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return ServiceResult.Fail("Đơn đang được xử lý ở phiên khác. Vui lòng tải lại trang và kiểm tra trước khi thử lại.", "CONCURRENCY_CONFLICT");
        }
        catch (DbUpdateConcurrencyException)
        {
            await SafeRollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return ServiceResult.Fail(
                "Xung đột thao tác đồng thời: Đơn thuê vừa được chốt quyết toán ở phiên làm việc khác. Vui lòng tải lại trang!",
                "CONCURRENCY_CONFLICT");
        }
        catch (DbUpdateException)
        {
            await SafeRollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return ServiceResult.Fail(
                "Không thể chốt quyết toán do xung đột dữ liệu đồng thời. Vui lòng tải lại đơn để kiểm tra!",
                "CONCURRENCY_CONFLICT");
        }
    }

    // Forms submit datetime-local at minute precision; do not reject a valid same-minute entry.
    private static DateTime AtMinutePrecision(DateTime value) =>
        new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, DateTimeKind.Unspecified);

    private static bool CanCustomerViewFullPlate(RentalOrderStatus status) =>
        status is RentalOrderStatus.Confirmed or RentalOrderStatus.InProgress or RentalOrderStatus.Completed;

    private static string Truncate(string? value, int maxLength = 500)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static string? TruncateOrNull(string? value, int maxLength = 500)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private AdminOrderListItemVm MapAdminOrderListItem(RentalOrder o, DateTime now) =>
        new()
        {
            Id = o.Id,
            OrderCode = o.OrderCode,
            CustomerId = o.UserId,
            CustomerName = o.User?.FullName ?? "Khách hàng",
            CustomerPhone = o.User?.PhoneNumber ?? string.Empty,
            CustomerLateCancelOrNoShowCount = o.User?.LateCancelOrNoShowCount ?? 0,
            VehicleId = o.VehicleId,
            VehicleName = o.Vehicle is not null ? $"{o.Vehicle.Brand} {o.Vehicle.ModelName}" : "Xe máy",
            LicensePlate = o.Vehicle?.LicensePlate ?? string.Empty,
            PickupExpectedAt = o.PickupExpectedAt,
            ReturnExpectedAt = o.ReturnExpectedAt,
            RentalDays = o.RentalDays,
            ExpectedRentalAmount = o.ExpectedRentalAmount,
            RequiredDeposit = o.RequiredDeposit,
            Status = o.Status,
            CancelSubType = o.CancelSubType,
            HasPendingCancelRequest = o.CancelRequests.Any(c => c.Status == CancelRequestStatus.Pending),
            IsNoShowOverdue = o.Status == RentalOrderStatus.Confirmed
                              && now >= o.PickupExpectedAt.AddHours(_policy.NoShowGraceHours),
            IsReturnOverdue = o.Status == RentalOrderStatus.InProgress
                              && now > o.ReturnExpectedAt.AddMinutes(_policy.LateReturnGraceMinutes),
            CreatedAt = o.CreatedAt
        };

    private async Task<string> GenerateUniqueOrderCodeAsync(DateTime now)
    {
        var datePart = now.ToString("yyyyMMdd");
        for (int attempt = 0; attempt < 15; attempt++)
        {
            int suffix = Random.Shared.Next(1000, 10000);
            string candidate = $"MR-{datePart}-{suffix:0000}";
            bool exists = await _db.RentalOrders.AsNoTracking().AnyAsync(o => o.OrderCode == candidate);
            if (!exists)
            {
                return candidate;
            }
        }

        return $"MR-{datePart}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
    }

    private static async Task SafeRollbackAsync(IDbContextTransaction? tx)
    {
        if (tx is null)
        {
            return;
        }

        try
        {
            await tx.RollbackAsync();
        }
        catch
        {
            // Giao dịch có thể đã tự động đóng bởi SQL Server khi xảy ra Deadlock 1205 hoặc THROW 50001
        }
    }
}
