using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Admin;

namespace MotoRent.Web.Services.Implementations;

/// <summary>
/// Triển khai nghiệp vụ thống kê Thực thu ròng tách bạch Tiền cọc giữ hộ (FR-29, BR-11, BR-12, TC-24).
/// </summary>
public class ReportService : IReportService
{
    private readonly MotoRentDbContext _db;
    private readonly RentalPolicyOptions _policy;

    public ReportService(MotoRentDbContext db, IOptions<RentalPolicyOptions>? policyOptions = null)
    {
        _db = db;
        _policy = policyOptions?.Value ?? new RentalPolicyOptions();
    }

    public Task<AdminDashboardVm> GetDashboardSummaryAsync() => GetDashboardSummaryAsync(null);

    public async Task<AdminDashboardVm> GetDashboardSummaryAsync(DateTime? asOfNow)
    {
        var now = asOfNow ?? VietnamTime.Now;
        var monthStart = new DateTime(now.Year, now.Month, 1);
        var nextMonthStart = monthStart.AddMonths(1);

        int noShowGraceHours = _policy.NoShowGraceHours > 0 ? _policy.NoShowGraceHours : 2;
        int lateReturnGraceMinutes = Math.Max(0, _policy.LateReturnGraceMinutes);
        var noShowThreshold = now.AddHours(-noShowGraceHours);

        // 1. Thống kê quy mô và trạng thái đội xe + số xe trống ngay lúc này (A3)
        var vehicleStatuses = await _db.Vehicles
            .AsNoTracking()
            .Select(v => v.Status)
            .ToListAsync();

        int availableVehiclesCount = vehicleStatuses.Count(s => s == VehicleStatus.Available);
        int maintenanceVehiclesCount = vehicleStatuses.Count(s => s == VehicleStatus.Maintenance);
        int retiredVehiclesCount = vehicleStatuses.Count(s => s == VehicleStatus.Retired);
        int totalActiveVehiclesCount = availableVehiclesCount + maintenanceVehiclesCount;

        int availableRightNowCount = await CountAvailableVehiclesRightNowAsync(now);
        int busyRightNowCount = Math.Max(0, availableVehiclesCount - availableRightNowCount);

        // 2. Đếm nhanh đơn theo trạng thái vận hành và yêu cầu hủy đang chờ xử lý
        var orderStatusRows = await _db.RentalOrders
            .AsNoTracking()
            .Select(o => new { o.Id, o.Status })
            .ToListAsync();

        int pendingOrdersCount = orderStatusRows.Count(o => o.Status == RentalOrderStatus.Pending);
        int confirmedOrdersCount = orderStatusRows.Count(o => o.Status == RentalOrderStatus.Confirmed);
        int inProgressOrdersCount = orderStatusRows.Count(o => o.Status == RentalOrderStatus.InProgress);
        int completedOrdersCount = orderStatusRows.Count(o => o.Status == RentalOrderStatus.Completed);

        // 3. Thực thu ròng tháng hiện tại (BR-11: RentalFee + Surcharge - Refund, tách riêng Deposit/DepositRefund)
        var monthlyPayments = await _db.Payments
            .AsNoTracking()
            .Where(p => p.PaidAt >= monthStart && p.PaidAt < nextMonthStart)
            .Select(p => new { p.PaymentType, p.Amount })
            .ToListAsync();

        decimal monthlyRentalFee = monthlyPayments
            .Where(p => p.PaymentType == PaymentType.RentalFee)
            .Sum(p => p.Amount);

        decimal monthlySurcharge = monthlyPayments
            .Where(p => p.PaymentType == PaymentType.Surcharge)
            .Sum(p => p.Amount);

        decimal monthlyRevenueRefund = monthlyPayments
            .Where(p => p.PaymentType == PaymentType.Refund)
            .Sum(p => p.Amount);

        decimal monthlyNetRevenue = monthlyRentalFee + monthlySurcharge - monthlyRevenueRefund;

        // 4. Số dư tiền cọc đang giữ hộ toàn cửa hàng (BR-12)
        decimal totalDepositHeld = await ComputeCurrentDepositHeldAsync();

        // 5. Danh sách yêu cầu hủy đang chờ xử lý (lấy đầy đủ để liên kết chéo với bảng quá hạn nhận - A2)
        var rawCancelRequests = await _db.CancelRequests
            .AsNoTracking()
            .Include(c => c.RentalOrder)
                .ThenInclude(o => o!.User)
            .Include(c => c.RentalOrder)
                .ThenInclude(o => o!.Vehicle)
            .Where(c => c.Status == CancelRequestStatus.Pending
                     && c.RentalOrder != null
                     && c.RentalOrder.Status == RentalOrderStatus.Confirmed)
            .OrderByDescending(c => c.IsWithin24Hours)
            .ThenBy(c => c.RentalOrder!.PickupExpectedAt)
            .ThenByDescending(c => c.RequestedAt)
            .ToListAsync();

        var pendingCancelRequests = rawCancelRequests.Select(c => new DashboardCancelRequestVm
        {
            CancelRequestId = c.Id,
            OrderId = c.RentalOrderId,
            OrderCode = c.RentalOrder?.OrderCode ?? $"#{c.RentalOrderId}",
            CustomerName = c.RentalOrder?.User?.FullName ?? "Khách hàng",
            CustomerPhone = c.RentalOrder?.User?.PhoneNumber ?? string.Empty,
            VehicleName = c.RentalOrder?.Vehicle != null
                ? $"{c.RentalOrder.Vehicle.Brand} {c.RentalOrder.Vehicle.ModelName}"
                : string.Empty,
            LicensePlate = c.RentalOrder?.Vehicle?.LicensePlate ?? string.Empty,
            PickupExpectedAt = c.RentalOrder?.PickupExpectedAt ?? DateTime.MinValue,
            ReturnExpectedAt = c.RentalOrder?.ReturnExpectedAt ?? DateTime.MinValue,
            Reason = c.Reason,
            IsWithin24Hours = c.IsWithin24Hours,
            RequestedAt = c.RequestedAt
        }).ToList();

        int pendingCancelRequestsCount = pendingCancelRequests.Count;

        var pendingCancelByOrderId = pendingCancelRequests
            .GroupBy(c => c.OrderId)
            .ToDictionary(g => g.Key, g => g.First());

        // 6. Cảnh báo đỏ: Đơn Confirmed quá hạn nhận xe >= 2 giờ (nguy cơ khách không đến - A1, A2)
        var rawOverduePickups = await _db.RentalOrders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Vehicle)
            .Where(o => o.Status == RentalOrderStatus.Confirmed && o.PickupExpectedAt <= noShowThreshold)
            .OrderBy(o => o.PickupExpectedAt)
            .ThenBy(o => o.Id)
            .ToListAsync();

        var overdueNoShowOrders = rawOverduePickups
            .Select(o =>
            {
                int overdueMinutes = (int)Math.Floor((now - o.PickupExpectedAt).TotalMinutes);
                pendingCancelByOrderId.TryGetValue(o.Id, out var linkedCancel);

                return new DashboardOverduePickupVm
                {
                    OrderId = o.Id,
                    OrderCode = o.OrderCode,
                    CustomerName = o.User?.FullName ?? "Khách hàng",
                    CustomerPhone = o.User?.PhoneNumber ?? string.Empty,
                    VehicleName = o.Vehicle != null ? $"{o.Vehicle.Brand} {o.Vehicle.ModelName}" : string.Empty,
                    LicensePlate = o.Vehicle?.LicensePlate ?? string.Empty,
                    PickupExpectedAt = o.PickupExpectedAt,
                    ReturnExpectedAt = o.ReturnExpectedAt,
                    OverdueMinutes = overdueMinutes,
                    OverdueHours = Math.Round((decimal)Math.Max(0, overdueMinutes) / 60m, 1),
                    OverdueDurationText = overdueMinutes > 0 ? VietnamTime.FormatDuration(overdueMinutes) : string.Empty,
                    HasPendingCancelRequest = linkedCancel is not null,
                    PendingCancelRequestId = linkedCancel?.CancelRequestId
                };
            })
            .Where(x => x.OverdueMinutes > 0)
            .ToList();

        // 7. Cảnh báo cam: Đơn InProgress đã quá giờ hẹn trả xe theo số phút nguyên > 0 (A1)
        var rawLateReturns = await _db.RentalOrders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Vehicle)
            .Where(o => o.Status == RentalOrderStatus.InProgress && o.ReturnExpectedAt < now)
            .OrderBy(o => o.ReturnExpectedAt)
            .ThenBy(o => o.Id)
            .ToListAsync();

        var lateReturnOrders = rawLateReturns
            .Select(o =>
            {
                int lateMinutes = (int)Math.Floor((now - o.ReturnExpectedAt).TotalMinutes);
                int billedLateHours = lateMinutes <= lateReturnGraceMinutes
                    ? 0
                    : (lateMinutes + 59) / 60;
                int suggestedLateDays = RentalPriceCalculator.CalculateLateDays(
                    o.ReturnExpectedAt,
                    now,
                    lateReturnGraceMinutes);
                decimal suggestedLateFee = RentalPriceCalculator.CalculateSuggestedLateFee(
                    o.ReturnExpectedAt,
                    now,
                    o.UnitPriceSnapshot,
                    lateReturnGraceMinutes);

                return new DashboardLateReturnVm
                {
                    OrderId = o.Id,
                    OrderCode = o.OrderCode,
                    CustomerName = o.User?.FullName ?? "Khách hàng",
                    CustomerPhone = o.User?.PhoneNumber ?? string.Empty,
                    VehicleName = o.Vehicle != null ? $"{o.Vehicle.Brand} {o.Vehicle.ModelName}" : string.Empty,
                    LicensePlate = o.Vehicle?.LicensePlate ?? string.Empty,
                    PickupActualAt = o.PickupActualAt,
                    ReturnExpectedAt = o.ReturnExpectedAt,
                    LateMinutes = lateMinutes,
                    OverdueHours = Math.Round((decimal)Math.Max(0, lateMinutes) / 60m, 1),
                    BilledLateHours = billedLateHours,
                    SuggestedLateDays = suggestedLateDays,
                    SuggestedLateFee = suggestedLateFee,
                    OverdueDurationText = lateMinutes > 0 ? VietnamTime.FormatDuration(lateMinutes) : string.Empty
                };
            })
            .Where(x => x.LateMinutes > 0)
            .ToList();

        // 8. 8 đơn Pending có giờ nhận gần nhất kèm cảnh báo trùng lịch gộp 1 truy vấn (A4, B3)
        var recentPendingOrders = await GetPendingOrdersWithConflictsAsync(8, now);

        // 9. Lịch giao & nhận xe hôm nay và ngày mai (B2)
        var schedule = await GetTodayTomorrowScheduleAsync(5, now);

        // 10. Tổng "Cần xử lý ngay" không đếm trùng đơn vừa quá hạn nhận vừa xin hủy (A2, B1)
        var urgentOrderIds = new HashSet<int>();
        foreach (var o in overdueNoShowOrders) urgentOrderIds.Add(o.OrderId);
        foreach (var o in lateReturnOrders) urgentOrderIds.Add(o.OrderId);
        foreach (var c in pendingCancelRequests) urgentOrderIds.Add(c.OrderId);
        foreach (var o in orderStatusRows.Where(x => x.Status == RentalOrderStatus.Pending)) urgentOrderIds.Add(o.Id);

        string defaultUrgentTab = overdueNoShowOrders.Count > 0 ? "overdue-pickup"
            : lateReturnOrders.Count > 0 ? "late-return"
            : pendingCancelRequestsCount > 0 ? "cancel-requests"
            : "pending-orders";

        return new AdminDashboardVm
        {
            CurrentMonthLabel = $"Tháng {now:MM/yyyy}",
            GeneratedAt = now,
            MonthlyRentalFee = monthlyRentalFee,
            MonthlySurcharge = monthlySurcharge,
            MonthlyRevenueRefund = monthlyRevenueRefund,
            MonthlyNetRevenue = monthlyNetRevenue,
            TotalDepositHeld = totalDepositHeld,
            PendingOrdersCount = pendingOrdersCount,
            ConfirmedOrdersCount = confirmedOrdersCount,
            InProgressOrdersCount = inProgressOrdersCount,
            CompletedOrdersCount = completedOrdersCount,
            PendingCancelRequestsCount = pendingCancelRequestsCount,
            AvailableVehiclesCount = availableVehiclesCount,
            AvailableRightNowVehiclesCount = availableRightNowCount,
            BusyRightNowVehiclesCount = busyRightNowCount,
            TotalActiveVehiclesCount = totalActiveVehiclesCount,
            MaintenanceVehiclesCount = maintenanceVehiclesCount,
            RetiredVehiclesCount = retiredVehiclesCount,
            UrgentActionTotalCount = urgentOrderIds.Count,
            DefaultUrgentTab = defaultUrgentTab,
            UpcomingPickupsTodayTomorrow = schedule.Pickups,
            UpcomingPickupsTotalCount = schedule.TotalPickups,
            UpcomingReturnsTodayTomorrow = schedule.Returns,
            UpcomingReturnsTotalCount = schedule.TotalReturns,
            OverdueNoShowOrders = overdueNoShowOrders,
            LateReturnOrders = lateReturnOrders,
            RecentPendingOrders = recentPendingOrders,
            PendingCancelRequests = pendingCancelRequests
        };
    }

    /// <summary>
    /// Đếm số xe có trạng thái Available và KHÔNG có đơn Confirmed hoặc InProgress giao với thời điểm hiện tại.
    /// Quy tắc giao khoảng nửa mở: start1 &lt; end2 &amp;&amp; end1 &gt; start2 trên mốc [now, now + 1 tick),
    /// đồng thời loại trừ các xe InProgress đang lưu thông chưa trả (ReturnActualAt == null).
    /// </summary>
    public async Task<int> CountAvailableVehiclesRightNowAsync(DateTime? asOfNow = null)
    {
        var instantStart = asOfNow ?? VietnamTime.Now;
        var instantEnd = instantStart.AddTicks(1);

        return await _db.Vehicles
            .AsNoTracking()
            .Where(v => v.Status == VehicleStatus.Available
                     && !v.RentalOrders.Any(o =>
                         (o.Status == RentalOrderStatus.Confirmed
                             && o.PickupExpectedAt < instantEnd
                             && o.ReturnExpectedAt > instantStart)
                         || (o.Status == RentalOrderStatus.InProgress
                             && (o.PickupActualAt ?? o.PickupExpectedAt) < instantEnd
                             && (o.ReturnExpectedAt > instantStart || o.ReturnActualAt == null))))
            .CountAsync();
    }

    /// <summary>
    /// Lấy danh sách đơn Pending sắp theo giờ nhận dự kiến gần nhất (tăng dần) và kiểm tra gộp 1 truy vấn
    /// các đơn cạnh tranh (Pending khác cùng xe giao khoảng) hoặc xung đột (Confirmed/InProgress cùng xe giao khoảng).
    /// </summary>
    public async Task<IReadOnlyList<DashboardPendingOrderVm>> GetPendingOrdersWithConflictsAsync(
        int take = 8,
        DateTime? asOfNow = null)
    {
        var now = asOfNow ?? VietnamTime.Now;
        int safeTake = Math.Clamp(take, 1, 50);

        var rawPending = await _db.RentalOrders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Vehicle)
            .Where(o => o.Status == RentalOrderStatus.Pending)
            .OrderBy(o => o.PickupExpectedAt)
            .ThenBy(o => o.CreatedAt)
            .ThenBy(o => o.Id)
            .Take(safeTake)
            .ToListAsync();

        if (rawPending.Count == 0)
        {
            return Array.Empty<DashboardPendingOrderVm>();
        }

        var vehicleIds = rawPending.Select(o => o.VehicleId).Distinct().ToList();
        var minPickup = rawPending.Min(o => o.PickupExpectedAt);
        var maxReturn = rawPending.Max(o => o.ReturnExpectedAt);

        // Truy vấn gộp duy nhất cho toàn bộ danh sách (không N+1)
        var candidates = await _db.RentalOrders
            .AsNoTracking()
            .Where(o => vehicleIds.Contains(o.VehicleId)
                     && (o.Status == RentalOrderStatus.Pending
                         || o.Status == RentalOrderStatus.Confirmed
                         || o.Status == RentalOrderStatus.InProgress)
                     && o.PickupExpectedAt < maxReturn
                     && o.ReturnExpectedAt > minPickup)
            .OrderBy(o => o.PickupExpectedAt)
            .ThenBy(o => o.Id)
            .Select(o => new
            {
                o.Id,
                o.OrderCode,
                o.VehicleId,
                o.Status,
                o.PickupExpectedAt,
                o.ReturnExpectedAt
            })
            .ToListAsync();

        var candidatesByVehicle = candidates
            .GroupBy(c => c.VehicleId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<DashboardPendingOrderVm>(rawPending.Count);
        foreach (var o in rawPending)
        {
            bool hasActiveConflict = false;
            var competingCodes = new List<string>();

            if (candidatesByVehicle.TryGetValue(o.VehicleId, out var sameVehicleOrders))
            {
                foreach (var other in sameVehicleOrders)
                {
                    if (other.Id == o.Id)
                    {
                        continue;
                    }

                    if (!RentalPriceCalculator.IsOverlapping(
                            o.PickupExpectedAt,
                            o.ReturnExpectedAt,
                            other.PickupExpectedAt,
                            other.ReturnExpectedAt))
                    {
                        continue;
                    }

                    if (other.Status == RentalOrderStatus.Confirmed || other.Status == RentalOrderStatus.InProgress)
                    {
                        hasActiveConflict = true;
                    }
                    else if (other.Status == RentalOrderStatus.Pending)
                    {
                        competingCodes.Add(ExtractShortOrderCode(other.OrderCode));
                    }
                }
            }

            int waitMinutes = Math.Max(0, (int)Math.Floor((now - o.CreatedAt).TotalMinutes));
            string waitingText = $"Đã chờ {VietnamTime.FormatDuration(waitMinutes)}";
            string pickupRelativeText = FormatPickupRelativeText(o.PickupExpectedAt, now);

            var displayedCodes = competingCodes.Take(2).ToList();
            int extraCompeting = Math.Max(0, competingCodes.Count - displayedCodes.Count);
            string competingBadgeText = displayedCodes.Count == 0
                ? string.Empty
                : extraCompeting > 0
                    ? $"Trùng lịch với {string.Join(", ", displayedCodes)} +{extraCompeting}"
                    : $"Trùng lịch với {string.Join(", ", displayedCodes)}";

            result.Add(new DashboardPendingOrderVm
            {
                OrderId = o.Id,
                OrderCode = o.OrderCode,
                VehicleId = o.VehicleId,
                CustomerName = o.User?.FullName ?? "Khách hàng",
                CustomerPhone = o.User?.PhoneNumber ?? string.Empty,
                VehicleName = o.Vehicle != null ? $"{o.Vehicle.Brand} {o.Vehicle.ModelName}" : string.Empty,
                LicensePlate = o.Vehicle?.LicensePlate ?? string.Empty,
                PickupExpectedAt = o.PickupExpectedAt,
                ReturnExpectedAt = o.ReturnExpectedAt,
                RentalDays = o.RentalDays,
                ExpectedRentalAmount = o.ExpectedRentalAmount,
                RequiredDeposit = o.RequiredDeposit,
                CreatedAt = o.CreatedAt,
                IsPickupPastDue = o.PickupExpectedAt <= now,
                WaitingDurationText = waitingText,
                PickupRelativeText = pickupRelativeText,
                HasActiveScheduleConflict = hasActiveConflict,
                CompetingPendingShortCodes = displayedCodes,
                TotalCompetingPendingCount = competingCodes.Count,
                CompetingPendingBadgeText = competingBadgeText
            });
        }

        return result;
    }

    /// <summary>
    /// Truy vấn lịch giao xe (Confirmed) và nhận xe về (InProgress) trong hôm nay và ngày mai [today 00:00, today+2d 00:00).
    /// </summary>
    public async Task<(IReadOnlyList<DashboardScheduleItemVm> Pickups, int TotalPickups, IReadOnlyList<DashboardScheduleItemVm> Returns, int TotalReturns)> GetTodayTomorrowScheduleAsync(
        int take = 5,
        DateTime? asOfNow = null)
    {
        var now = asOfNow ?? VietnamTime.Now;
        var todayStart = now.Date;
        var windowEndExclusive = todayStart.AddDays(2);
        int safeTake = Math.Clamp(take, 1, 25);

        var pickupQuery = _db.RentalOrders
            .AsNoTracking()
            .Where(o => o.Status == RentalOrderStatus.Confirmed
                     && o.PickupExpectedAt >= todayStart
                     && o.PickupExpectedAt < windowEndExclusive);

        int totalPickups = await pickupQuery.CountAsync();
        var rawPickups = await pickupQuery
            .OrderBy(o => o.PickupExpectedAt)
            .ThenBy(o => o.Id)
            .Take(safeTake)
            .Select(o => new
            {
                o.Id,
                o.OrderCode,
                ScheduledAt = o.PickupExpectedAt,
                CustomerName = o.User != null ? o.User.FullName : "Khách hàng",
                CustomerPhone = o.User != null ? o.User.PhoneNumber : string.Empty,
                Brand = o.Vehicle != null ? o.Vehicle.Brand : string.Empty,
                ModelName = o.Vehicle != null ? o.Vehicle.ModelName : string.Empty,
                LicensePlate = o.Vehicle != null ? o.Vehicle.LicensePlate : string.Empty
            })
            .ToListAsync();

        var pickups = rawPickups.Select(x => new DashboardScheduleItemVm
        {
            OrderId = x.Id,
            OrderCode = x.OrderCode,
            ScheduledAt = x.ScheduledAt,
            IsToday = x.ScheduledAt.Date == todayStart,
            CustomerName = x.CustomerName,
            CustomerPhone = x.CustomerPhone,
            VehicleName = $"{x.Brand} {x.ModelName}".Trim(),
            LicensePlate = x.LicensePlate
        }).ToList();

        var returnQuery = _db.RentalOrders
            .AsNoTracking()
            .Where(o => o.Status == RentalOrderStatus.InProgress
                     && o.ReturnExpectedAt >= todayStart
                     && o.ReturnExpectedAt < windowEndExclusive);

        int totalReturns = await returnQuery.CountAsync();
        var rawReturns = await returnQuery
            .OrderBy(o => o.ReturnExpectedAt)
            .ThenBy(o => o.Id)
            .Take(safeTake)
            .Select(o => new
            {
                o.Id,
                o.OrderCode,
                ScheduledAt = o.ReturnExpectedAt,
                CustomerName = o.User != null ? o.User.FullName : "Khách hàng",
                CustomerPhone = o.User != null ? o.User.PhoneNumber : string.Empty,
                Brand = o.Vehicle != null ? o.Vehicle.Brand : string.Empty,
                ModelName = o.Vehicle != null ? o.Vehicle.ModelName : string.Empty,
                LicensePlate = o.Vehicle != null ? o.Vehicle.LicensePlate : string.Empty
            })
            .ToListAsync();

        var returns = rawReturns.Select(x => new DashboardScheduleItemVm
        {
            OrderId = x.Id,
            OrderCode = x.OrderCode,
            ScheduledAt = x.ScheduledAt,
            IsToday = x.ScheduledAt.Date == todayStart,
            CustomerName = x.CustomerName,
            CustomerPhone = x.CustomerPhone,
            VehicleName = $"{x.Brand} {x.ModelName}".Trim(),
            LicensePlate = x.LicensePlate
        }).ToList();

        return (pickups, totalPickups, returns, totalReturns);
    }

    public async Task<RevenueReportResultVm> GetRevenueReportAsync(RevenueReportFilterVm? filter = null)
    {
        filter ??= new RevenueReportFilterVm();
        var today = VietnamTime.Today;

        string groupBy = string.Equals(filter.GroupBy?.Trim(), "month", StringComparison.OrdinalIgnoreCase)
            ? "month"
            : "day";

        DateTime defaultFrom = groupBy == "month"
            ? new DateTime(today.Year, today.Month, 1).AddMonths(-1)
            : today.AddDays(-29);

        DateTime fromDate = (filter.FromDate ?? defaultFrom).Date;
        DateTime toDate = (filter.ToDate ?? today).Date;

        if (fromDate > toDate)
        {
            (fromDate, toDate) = (toDate, fromDate);
        }

        filter.FromDate = fromDate;
        filter.ToDate = toDate;
        filter.GroupBy = groupBy;

        DateTime rangeStart = fromDate;
        DateTime rangeEndExclusive = toDate < DateTime.MaxValue.Date ? toDate.AddDays(1) : DateTime.MaxValue;

        // 1. Lấy toàn bộ giao dịch thanh toán trong khoảng [FromDate, ToDate.AddDays(1))
        var paymentsInPeriod = await _db.Payments
            .AsNoTracking()
            .Where(p => p.PaidAt >= rangeStart && p.PaidAt < rangeEndExclusive)
            .Select(p => new
            {
                p.RentalOrderId,
                p.PaymentType,
                p.PaymentMethod,
                p.Amount,
                p.PaidAt
            })
            .ToListAsync();

        decimal totalRentalFee = paymentsInPeriod
            .Where(p => p.PaymentType == PaymentType.RentalFee)
            .Sum(p => p.Amount);

        decimal totalSurcharge = paymentsInPeriod
            .Where(p => p.PaymentType == PaymentType.Surcharge)
            .Sum(p => p.Amount);

        decimal totalRevenueRefund = paymentsInPeriod
            .Where(p => p.PaymentType == PaymentType.Refund)
            .Sum(p => p.Amount);

        decimal totalNetRevenue = totalRentalFee + totalSurcharge - totalRevenueRefund;

        decimal cashRevenueCollected = paymentsInPeriod
            .Where(p => p.PaymentMethod == PaymentMethod.Cash
                     && (p.PaymentType == PaymentType.RentalFee || p.PaymentType == PaymentType.Surcharge))
            .Sum(p => p.Amount);

        decimal bankTransferRevenueCollected = paymentsInPeriod
            .Where(p => p.PaymentMethod == PaymentMethod.BankTransfer
                     && (p.PaymentType == PaymentType.RentalFee || p.PaymentType == PaymentType.Surcharge))
            .Sum(p => p.Amount);

        decimal totalDepositCollected = paymentsInPeriod
            .Where(p => p.PaymentType == PaymentType.Deposit)
            .Sum(p => p.Amount);

        decimal totalDepositRefunded = paymentsInPeriod
            .Where(p => p.PaymentType == PaymentType.DepositRefund)
            .Sum(p => p.Amount);

        decimal totalDepositOffset = paymentsInPeriod
            .Where(p => p.PaymentMethod == PaymentMethod.DepositOffset
                     && (p.PaymentType == PaymentType.RentalFee || p.PaymentType == PaymentType.Surcharge))
            .Sum(p => p.Amount);

        decimal currentTotalDepositHeld = await ComputeCurrentDepositHeldAsync();

        // 2. Lấy các đơn thuê tạo mới hoặc hoàn tất trong kỳ [rangeStart, rangeEndExclusive)
        var relevantOrders = await _db.RentalOrders
            .AsNoTracking()
            .Where(o => (o.CreatedAt >= rangeStart && o.CreatedAt < rangeEndExclusive)
                     || (o.Status == RentalOrderStatus.Completed
                         && o.ReturnActualAt.HasValue
                         && o.ReturnActualAt.Value >= rangeStart
                         && o.ReturnActualAt.Value < rangeEndExclusive))
            .Select(o => new
            {
                o.Id,
                o.VehicleId,
                o.Status,
                o.CancelSubType,
                o.CreatedAt,
                o.ReturnActualAt
            })
            .ToListAsync();

        var ordersCreatedInPeriod = relevantOrders
            .Where(o => o.CreatedAt >= rangeStart && o.CreatedAt < rangeEndExclusive)
            .ToList();

        var ordersCompletedInPeriod = relevantOrders
            .Where(o => o.Status == RentalOrderStatus.Completed &&
                        (o.ReturnActualAt ?? o.CreatedAt) >= rangeStart &&
                        (o.ReturnActualAt ?? o.CreatedAt) < rangeEndExclusive)
            .ToList();

        int totalOrdersCount = ordersCreatedInPeriod.Count;
        int pendingOrdersCount = ordersCreatedInPeriod.Count(o => o.Status == RentalOrderStatus.Pending);
        int confirmedOrdersCount = ordersCreatedInPeriod.Count(o => o.Status == RentalOrderStatus.Confirmed);
        int inProgressOrdersCount = ordersCreatedInPeriod.Count(o => o.Status == RentalOrderStatus.InProgress);
        int completedOrdersCount = ordersCreatedInPeriod.Count(o => o.Status == RentalOrderStatus.Completed);
        int rejectedOrdersCount = ordersCreatedInPeriod.Count(o => o.Status == RentalOrderStatus.Rejected);
        int cancelledOrdersCount = ordersCreatedInPeriod.Count(o => o.Status == RentalOrderStatus.Cancelled);
        int noShowCancelledCount = ordersCreatedInPeriod.Count(o =>
            o.Status == RentalOrderStatus.Cancelled && o.CancelSubType == CancelSubType.NoShow);

        // 3. Nhóm bảng đối soát PeriodRows theo ngày (dd/MM/yyyy) hoặc tháng (MM/yyyy)
        var bucketDates = new SortedSet<DateTime>();
        foreach (var p in paymentsInPeriod)
        {
            bucketDates.Add(GetBucketStart(p.PaidAt, groupBy));
        }
        foreach (var o in ordersCreatedInPeriod)
        {
            bucketDates.Add(GetBucketStart(o.CreatedAt, groupBy));
        }
        foreach (var o in ordersCompletedInPeriod)
        {
            bucketDates.Add(GetBucketStart(o.ReturnActualAt ?? o.CreatedAt, groupBy));
        }

        var paymentsByBucket = paymentsInPeriod
            .GroupBy(p => GetBucketStart(p.PaidAt, groupBy))
            .ToDictionary(g => g.Key, g => g.ToList());

        var createdCountByBucket = ordersCreatedInPeriod
            .GroupBy(o => GetBucketStart(o.CreatedAt, groupBy))
            .ToDictionary(g => g.Key, g => g.Count());

        var completedCountByBucket = ordersCompletedInPeriod
            .GroupBy(o => GetBucketStart(o.ReturnActualAt ?? o.CreatedAt, groupBy))
            .ToDictionary(g => g.Key, g => g.Count());

        var periodRows = new List<RevenuePeriodRowVm>(bucketDates.Count);
        foreach (var bucket in bucketDates)
        {
            paymentsByBucket.TryGetValue(bucket, out var bucketPayments);
            createdCountByBucket.TryGetValue(bucket, out int bucketOrdersCount);
            completedCountByBucket.TryGetValue(bucket, out int bucketCompletedCount);

            decimal rentalFee = bucketPayments?.Where(p => p.PaymentType == PaymentType.RentalFee).Sum(p => p.Amount) ?? 0m;
            decimal surcharge = bucketPayments?.Where(p => p.PaymentType == PaymentType.Surcharge).Sum(p => p.Amount) ?? 0m;
            decimal refund = bucketPayments?.Where(p => p.PaymentType == PaymentType.Refund).Sum(p => p.Amount) ?? 0m;
            decimal depositIn = bucketPayments?.Where(p => p.PaymentType == PaymentType.Deposit).Sum(p => p.Amount) ?? 0m;
            decimal depositOut = bucketPayments?.Where(p => p.PaymentType == PaymentType.DepositRefund).Sum(p => p.Amount) ?? 0m;

            periodRows.Add(new RevenuePeriodRowVm
            {
                PeriodStart = bucket,
                PeriodLabel = groupBy == "month" ? bucket.ToString("MM/yyyy") : bucket.ToString("dd/MM/yyyy"),
                OrdersCount = bucketOrdersCount,
                CompletedOrdersCount = bucketCompletedCount,
                RentalFeeAmount = rentalFee,
                SurchargeAmount = surcharge,
                RefundAmount = refund,
                NetRevenue = rentalFee + surcharge - refund,
                DepositCollectedAmount = depositIn,
                DepositRefundedAmount = depositOut
            });
        }

        decimal maxPeriodRevenue = periodRows.Count > 0 ? periodRows.Max(r => r.NetRevenue) : 0m;
        if (maxPeriodRevenue > 0m)
        {
            foreach (var row in periodRows)
            {
                row.RevenueSharePercent = row.NetRevenue > 0m
                    ? Math.Round(row.NetRevenue / maxPeriodRevenue * 100m, 1)
                    : 0m;
            }
        }

        // 4. Top 5 chiếc xe có doanh thu thực thu / số chuyến hoàn tất cao nhất trong kỳ
        var paymentOrderIds = paymentsInPeriod
            .Select(p => p.RentalOrderId)
            .Distinct()
            .ToList();

        var orderToVehicleMap = new Dictionary<int, int>();
        foreach (var o in relevantOrders)
        {
            orderToVehicleMap[o.Id] = o.VehicleId;
        }

        var missingOrderIds = paymentOrderIds
            .Where(id => !orderToVehicleMap.ContainsKey(id))
            .ToList();

        if (missingOrderIds.Count > 0)
        {
            var extraPairs = await _db.RentalOrders
                .AsNoTracking()
                .Where(o => missingOrderIds.Contains(o.Id))
                .Select(o => new { o.Id, o.VehicleId })
                .ToListAsync();

            foreach (var pair in extraPairs)
            {
                orderToVehicleMap[pair.Id] = pair.VehicleId;
            }
        }

        var vehicleAccumulators = new Dictionary<int, VehicleRevenueAccumulator>();

        foreach (var p in paymentsInPeriod)
        {
            if (!orderToVehicleMap.TryGetValue(p.RentalOrderId, out int vehicleId) || vehicleId <= 0)
            {
                continue;
            }

            if (!vehicleAccumulators.TryGetValue(vehicleId, out var acc))
            {
                acc = new VehicleRevenueAccumulator();
                vehicleAccumulators[vehicleId] = acc;
            }

            switch (p.PaymentType)
            {
                case PaymentType.RentalFee:
                    acc.RentalFee += p.Amount;
                    break;
                case PaymentType.Surcharge:
                    acc.Surcharge += p.Amount;
                    break;
                case PaymentType.Refund:
                    acc.Refund += p.Amount;
                    break;
            }
        }

        foreach (var o in ordersCompletedInPeriod)
        {
            if (!vehicleAccumulators.TryGetValue(o.VehicleId, out var acc))
            {
                acc = new VehicleRevenueAccumulator();
                vehicleAccumulators[o.VehicleId] = acc;
            }
            acc.CompletedTrips++;
        }

        foreach (var o in ordersCreatedInPeriod)
        {
            if (!vehicleAccumulators.TryGetValue(o.VehicleId, out var acc))
            {
                acc = new VehicleRevenueAccumulator();
                vehicleAccumulators[o.VehicleId] = acc;
            }
            acc.TotalOrders++;
        }

        var rankedVehicleEntries = vehicleAccumulators
            .Where(kv => kv.Value.NetRevenue > 0m
                      || kv.Value.CompletedTrips > 0
                      || kv.Value.RentalFee > 0m
                      || kv.Value.Surcharge > 0m)
            .OrderByDescending(kv => kv.Value.NetRevenue)
            .ThenByDescending(kv => kv.Value.CompletedTrips)
            .ThenByDescending(kv => kv.Value.TotalOrders)
            .ThenBy(kv => kv.Key)
            .Take(5)
            .ToList();

        var topVehicles = new List<TopVehicleRevenueVm>();
        if (rankedVehicleEntries.Count > 0)
        {
            var topVehicleIds = rankedVehicleEntries.Select(kv => kv.Key).ToList();
            var vehicleInfos = await _db.Vehicles
                .AsNoTracking()
                .Include(v => v.VehicleType)
                .Where(v => topVehicleIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id);

            decimal maxVehicleNetRevenue = rankedVehicleEntries.Max(kv => kv.Value.NetRevenue);

            foreach (var (vehicleId, acc) in rankedVehicleEntries)
            {
                vehicleInfos.TryGetValue(vehicleId, out var vehicle);
                topVehicles.Add(new TopVehicleRevenueVm
                {
                    VehicleId = vehicleId,
                    LicensePlate = vehicle?.LicensePlate ?? $"#{vehicleId}",
                    Brand = vehicle?.Brand ?? string.Empty,
                    ModelName = vehicle?.ModelName ?? string.Empty,
                    VehicleTypeName = vehicle?.VehicleType?.Name ?? string.Empty,
                    DailyPrice = vehicle?.DailyPrice ?? 0m,
                    CompletedTripsCount = acc.CompletedTrips,
                    TotalOrdersCount = acc.TotalOrders,
                    RentalFeeAmount = acc.RentalFee,
                    SurchargeAmount = acc.Surcharge,
                    RefundAmount = acc.Refund,
                    NetRevenue = acc.NetRevenue,
                    RevenueSharePercent = maxVehicleNetRevenue > 0m && acc.NetRevenue > 0m
                        ? Math.Round(acc.NetRevenue / maxVehicleNetRevenue * 100m, 1)
                        : 0m
                });
            }
        }

        return new RevenueReportResultVm
        {
            Filter = filter,
            NormalizedFromDate = fromDate,
            NormalizedToDate = toDate,
            NormalizedGroupBy = groupBy,
            TotalOrdersCount = totalOrdersCount,
            PendingOrdersCount = pendingOrdersCount,
            ConfirmedOrdersCount = confirmedOrdersCount,
            InProgressOrdersCount = inProgressOrdersCount,
            CompletedOrdersCount = completedOrdersCount,
            RejectedOrdersCount = rejectedOrdersCount,
            CancelledOrdersCount = cancelledOrdersCount,
            NoShowCancelledCount = noShowCancelledCount,
            TotalRentalFee = totalRentalFee,
            TotalSurcharge = totalSurcharge,
            TotalRevenueRefund = totalRevenueRefund,
            TotalNetRevenue = totalNetRevenue,
            CashRevenueCollected = cashRevenueCollected,
            BankTransferRevenueCollected = bankTransferRevenueCollected,
            TotalDepositCollected = totalDepositCollected,
            TotalDepositRefunded = totalDepositRefunded,
            TotalDepositOffset = totalDepositOffset,
            CurrentTotalDepositHeld = currentTotalDepositHeld,
            PeriodRows = periodRows,
            TopVehicles = topVehicles
        };
    }

    /// <summary>
    /// Số dư tiền cọc đang giữ hộ toàn cửa hàng theo đúng công thức BR-12:
    /// Sum(Deposit) - Sum(DepositRefund) - Sum(DepositOffset && (RentalFee || Surcharge)).
    /// Giữ nguyên số dư âm để báo cáo và dashboard cảnh báo sổ cọc cần đối soát.
    /// </summary>
    private async Task<decimal> ComputeCurrentDepositHeldAsync()
    {
        var depositPayments = await _db.Payments
            .AsNoTracking()
            .Where(p => p.PaymentType == PaymentType.Deposit
                     || p.PaymentType == PaymentType.DepositRefund
                     || p.PaymentMethod == PaymentMethod.DepositOffset)
            .Select(p => new { p.PaymentType, p.PaymentMethod, p.Amount })
            .ToListAsync();

        decimal totalDeposit = depositPayments
            .Where(p => p.PaymentType == PaymentType.Deposit)
            .Sum(p => p.Amount);

        decimal totalDepositRefund = depositPayments
            .Where(p => p.PaymentType == PaymentType.DepositRefund)
            .Sum(p => p.Amount);

        decimal totalDepositOffset = depositPayments
            .Where(p => p.PaymentMethod == PaymentMethod.DepositOffset
                     && (p.PaymentType == PaymentType.RentalFee || p.PaymentType == PaymentType.Surcharge))
            .Sum(p => p.Amount);

        return totalDeposit - totalDepositRefund - totalDepositOffset;
    }

    private static DateTime GetBucketStart(DateTime dateTime, string groupBy)
    {
        return groupBy == "month"
            ? new DateTime(dateTime.Year, dateTime.Month, 1)
            : dateTime.Date;
    }

    private static string ExtractShortOrderCode(string orderCode)
    {
        if (string.IsNullOrWhiteSpace(orderCode))
        {
            return "#?";
        }

        string trimmed = orderCode.Trim();
        if (trimmed.StartsWith('#'))
        {
            return trimmed;
        }

        int lastDash = trimmed.LastIndexOf('-');
        if (lastDash >= 0 && lastDash < trimmed.Length - 1)
        {
            return $"#{trimmed[(lastDash + 1)..]}";
        }

        return $"#{trimmed}";
    }

    private static string FormatPickupRelativeText(DateTime pickupExpectedAt, DateTime now)
    {
        if (pickupExpectedAt <= now)
        {
            return "Đã qua giờ hẹn nhận";
        }

        if (pickupExpectedAt.Date == now.Date)
        {
            return "Nhận hôm nay";
        }

        int untilMinutes = Math.Max(1, (int)Math.Floor((pickupExpectedAt - now).TotalMinutes));
        int days = untilMinutes / 1440;
        int hours = (untilMinutes % 1440) / 60;
        int minutes = untilMinutes % 60;

        if (days > 0 && hours > 0)
        {
            return $"Nhận sau {days} ngày {hours} giờ";
        }

        if (days > 0)
        {
            return $"Nhận sau {days} ngày";
        }

        if (hours > 0)
        {
            return $"Nhận sau {hours} giờ";
        }

        return $"Nhận sau {minutes} phút";
    }

    private sealed class VehicleRevenueAccumulator
    {
        public decimal RentalFee { get; set; }
        public decimal Surcharge { get; set; }
        public decimal Refund { get; set; }
        public int CompletedTrips { get; set; }
        public int TotalOrders { get; set; }
        public decimal NetRevenue => RentalFee + Surcharge - Refund;
    }
}
