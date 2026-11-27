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

    public async Task<AdminDashboardVm> GetDashboardSummaryAsync()
    {
        var now = VietnamTime.Now;
        var monthStart = new DateTime(now.Year, now.Month, 1);
        var nextMonthStart = monthStart.AddMonths(1);

        int noShowGraceHours = _policy.NoShowGraceHours > 0 ? _policy.NoShowGraceHours : 2;
        int lateReturnGraceMinutes = Math.Max(0, _policy.LateReturnGraceMinutes);
        var noShowThreshold = now.AddHours(-noShowGraceHours);

        // 1. Thống kê quy mô và trạng thái đội xe
        var vehicleStatuses = await _db.Vehicles
            .AsNoTracking()
            .Select(v => v.Status)
            .ToListAsync();

        int availableVehiclesCount = vehicleStatuses.Count(s => s == VehicleStatus.Available);
        int maintenanceVehiclesCount = vehicleStatuses.Count(s => s == VehicleStatus.Maintenance);
        int retiredVehiclesCount = vehicleStatuses.Count(s => s == VehicleStatus.Retired);
        int totalActiveVehiclesCount = availableVehiclesCount + maintenanceVehiclesCount;

        // 2. Đếm nhanh đơn theo trạng thái vận hành và yêu cầu hủy đang chờ xử lý
        var orderStatuses = await _db.RentalOrders
            .AsNoTracking()
            .Select(o => o.Status)
            .ToListAsync();

        int pendingOrdersCount = orderStatuses.Count(s => s == RentalOrderStatus.Pending);
        int confirmedOrdersCount = orderStatuses.Count(s => s == RentalOrderStatus.Confirmed);
        int inProgressOrdersCount = orderStatuses.Count(s => s == RentalOrderStatus.InProgress);
        int completedOrdersCount = orderStatuses.Count(s => s == RentalOrderStatus.Completed);

        int pendingCancelRequestsCount = await _db.CancelRequests
            .AsNoTracking()
            .CountAsync(c => c.Status == CancelRequestStatus.Pending
                          && c.RentalOrder != null
                          && c.RentalOrder.Status == RentalOrderStatus.Confirmed);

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

        // 5. Cảnh báo đỏ: Đơn Confirmed quá hạn nhận xe >= 2 giờ (nguy cơ No-show)
        var rawOverduePickups = await _db.RentalOrders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Vehicle)
            .Where(o => o.Status == RentalOrderStatus.Confirmed && o.PickupExpectedAt <= noShowThreshold)
            .OrderBy(o => o.PickupExpectedAt)
            .ThenBy(o => o.Id)
            .ToListAsync();

        var overdueNoShowOrders = rawOverduePickups.Select(o =>
        {
            var elapsed = now - o.PickupExpectedAt;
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
                OverdueHours = Math.Round((decimal)Math.Max(0, elapsed.TotalHours), 1),
                OverdueDurationText = FormatDuration(elapsed)
            };
        }).ToList();

        // 6. Cảnh báo cam: Đơn InProgress đã quá giờ hẹn trả xe (đang trả trễ)
        var rawLateReturns = await _db.RentalOrders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Vehicle)
            .Where(o => o.Status == RentalOrderStatus.InProgress && o.ReturnExpectedAt < now)
            .OrderBy(o => o.ReturnExpectedAt)
            .ThenBy(o => o.Id)
            .ToListAsync();

        var lateReturnOrders = rawLateReturns.Select(o =>
        {
            var lateSpan = now - o.ReturnExpectedAt;
            int billedLateHours = lateSpan.TotalMinutes <= lateReturnGraceMinutes
                ? 0
                : (int)Math.Ceiling(lateSpan.TotalHours);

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
                OverdueHours = Math.Round((decimal)Math.Max(0.1, lateSpan.TotalHours), 1),
                BilledLateHours = billedLateHours,
                OverdueDurationText = FormatDuration(lateSpan)
            };
        }).ToList();

        // 7. 8 đơn Pending mới nhất đang chờ duyệt
        var rawRecentPending = await _db.RentalOrders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Vehicle)
            .Where(o => o.Status == RentalOrderStatus.Pending)
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Take(8)
            .ToListAsync();

        var recentPendingOrders = rawRecentPending.Select(o => new DashboardPendingOrderVm
        {
            OrderId = o.Id,
            OrderCode = o.OrderCode,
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
            IsPickupPastDue = o.PickupExpectedAt <= now
        }).ToList();

        // 8. Tối đa 5 yêu cầu hủy đang chờ xử lý mới nhất để điều hướng nhanh
        var rawCancelRequests = await _db.CancelRequests
            .AsNoTracking()
            .Include(c => c.RentalOrder)
                .ThenInclude(o => o!.User)
            .Include(c => c.RentalOrder)
                .ThenInclude(o => o!.Vehicle)
            .Where(c => c.Status == CancelRequestStatus.Pending
                     && c.RentalOrder != null
                     && c.RentalOrder.Status == RentalOrderStatus.Confirmed)
            .OrderByDescending(c => c.RequestedAt)
            .ThenByDescending(c => c.Id)
            .Take(5)
            .ToListAsync();

        var pendingCancelRequests = rawCancelRequests.Select(c => new DashboardCancelRequestVm
        {
            CancelRequestId = c.Id,
            OrderId = c.RentalOrderId,
            OrderCode = c.RentalOrder?.OrderCode ?? $"#{c.RentalOrderId}",
            CustomerName = c.RentalOrder?.User?.FullName ?? "Khách hàng",
            CustomerPhone = c.RentalOrder?.User?.PhoneNumber ?? string.Empty,
            LicensePlate = c.RentalOrder?.Vehicle?.LicensePlate ?? string.Empty,
            Reason = c.Reason,
            IsWithin24Hours = c.IsWithin24Hours,
            RequestedAt = c.RequestedAt
        }).ToList();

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
            TotalActiveVehiclesCount = totalActiveVehiclesCount,
            MaintenanceVehiclesCount = maintenanceVehiclesCount,
            RetiredVehiclesCount = retiredVehiclesCount,
            OverdueNoShowOrders = overdueNoShowOrders,
            LateReturnOrders = lateReturnOrders,
            RecentPendingOrders = recentPendingOrders,
            PendingCancelRequests = pendingCancelRequests
        };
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

    private static string FormatDuration(TimeSpan span)
    {
        if (span.TotalMinutes < 1)
        {
            return "Vừa quá hạn";
        }

        int totalMinutes = (int)Math.Floor(span.TotalMinutes);
        int days = totalMinutes / (24 * 60);
        int hours = (totalMinutes % (24 * 60)) / 60;
        int minutes = totalMinutes % 60;

        if (days > 0)
        {
            if (hours > 0)
            {
                return $"{days} ngày {hours} giờ";
            }

            return minutes > 0 ? $"{days} ngày {minutes} phút" : $"{days} ngày";
        }

        if (hours > 0)
        {
            return minutes > 0 ? $"{hours} giờ {minutes} phút" : $"{hours} giờ";
        }

        return $"{minutes} phút";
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
