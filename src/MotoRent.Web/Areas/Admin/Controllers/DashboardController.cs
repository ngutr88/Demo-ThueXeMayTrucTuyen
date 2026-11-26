using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Enums;

namespace MotoRent.Web.Areas.Admin.Controllers;

public class DashboardController : AdminBaseController
{
    private readonly MotoRentDbContext _db;

    public DashboardController(MotoRentDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var now = VietnamTime.Now;
        var monthStart = new DateTime(now.Year, now.Month, 1);

        var totalVehicles = await _db.Vehicles.CountAsync(v => v.Status != VehicleStatus.Retired);
        var availableVehicles = await _db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Available);
        var pendingOrders = await _db.RentalOrders.CountAsync(o => o.Status == RentalOrderStatus.Pending);
        var overdueNoShowCount = await _db.RentalOrders.CountAsync(o =>
            o.Status == RentalOrderStatus.Confirmed &&
            o.PickupExpectedAt.AddHours(2) <= now);

        // Thực thu tháng hiện tại = RentalFee + Surcharge - Refund (tách riêng cọc giữ hộ)
        var monthlyPayments = await _db.Payments
            .AsNoTracking()
            .Where(p => p.PaidAt >= monthStart)
            .ToListAsync();

        decimal monthlyNetRevenue = monthlyPayments
            .Where(p => p.PaymentType == PaymentType.RentalFee || p.PaymentType == PaymentType.Surcharge)
            .Sum(p => p.Amount)
            - monthlyPayments.Where(p => p.PaymentType == PaymentType.Refund).Sum(p => p.Amount);

        var allDepositPayments = await _db.Payments
            .AsNoTracking()
            .Where(p => p.PaymentType == PaymentType.Deposit
                     || p.PaymentType == PaymentType.DepositRefund
                     || p.PaymentMethod == PaymentMethod.DepositOffset)
            .ToListAsync();

        decimal depositHeld = allDepositPayments.Where(p => p.PaymentType == PaymentType.Deposit).Sum(p => p.Amount)
            - allDepositPayments.Where(p => p.PaymentType == PaymentType.DepositRefund).Sum(p => p.Amount)
            - allDepositPayments.Where(p => p.PaymentMethod == PaymentMethod.DepositOffset &&
                                            (p.PaymentType == PaymentType.RentalFee || p.PaymentType == PaymentType.Surcharge))
                                .Sum(p => p.Amount);

        ViewBag.TotalVehicles = totalVehicles;
        ViewBag.AvailableVehicles = availableVehicles;
        ViewBag.PendingOrders = pendingOrders;
        ViewBag.OverdueNoShowCount = overdueNoShowCount;
        ViewBag.MonthlyNetRevenue = monthlyNetRevenue;
        ViewBag.DepositHeld = Math.Max(0, depositHeld);
        ViewBag.CurrentMonthLabel = $"Tháng {now:MM/yyyy}";

        return View();
    }
}
