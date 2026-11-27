using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Implementations;
using MotoRent.Web.ViewModels.Admin;

namespace MotoRent.Tests;

[Trait("Category", "SqlServer")]
public class HandoverValidationRegressionTests
{
    [Fact]
    public async Task ConfirmExpiredPending_ClosesItWithoutHoldingVehicle()
    {
        await using var fixture = await BookingGuardSqlDatabase.CreateAsync();
        var orderId = await fixture.AddOrderAsync(RentalOrderStatus.Pending, VietnamTime.Now.AddHours(-1));
        await using var db = fixture.Open();
        var result = await BookingGuardSqlDatabase.Booking(db).ConfirmOrderAsync(orderId, fixture.AdminId);
        Assert.False(result.Success);
        Assert.Equal("ORDER_EXPIRED", result.ErrorCode);
        db.ChangeTracker.Clear();
        var order = await db.RentalOrders.SingleAsync();
        Assert.Equal(RentalOrderStatus.Cancelled, order.Status);
        Assert.Equal(CancelSubType.ExpiredPending, order.CancelSubType);
        Assert.True(order.HasUnreadCustomerUpdate);
        var history = Assert.Single(await db.OrderStatusHistories.ToListAsync());
        Assert.Equal(RentalOrderStatus.Cancelled, history.NewStatus);
        Assert.Null(history.ChangedByUserId);
    }

    [Fact]
    public async Task AdjacentBookingCannotPickUpUntilPreviousRentalIsReturned()
    {
        await using var fixture = await BookingGuardSqlDatabase.CreateAsync();
        var pickup = VietnamTime.Today.AddDays(-3).AddHours(8);
        await fixture.AddOrderAsync(RentalOrderStatus.InProgress, pickup);
        var nextId = await fixture.AddOrderAsync(RentalOrderStatus.Confirmed, pickup.AddDays(2));
        await using var db = fixture.Open();
        var result = await BookingGuardSqlDatabase.Booking(db).RecordPickupAsync(nextId, fixture.AdminId,
            new HandoverPickupVm { HandoverAt = pickup.AddDays(2), VehicleCondition = "OK", DepositCollected = 2_000_000m });
        Assert.False(result.Success);
        Assert.Equal("VEHICLE_STILL_ON_RENT", result.ErrorCode);
        Assert.Equal(RentalOrderStatus.Confirmed, (await db.RentalOrders.AsNoTracking().SingleAsync(order => order.Id == nextId)).Status);
        Assert.Empty(await db.HandoverRecords.ToListAsync());
        Assert.Empty(await db.Payments.ToListAsync());
        Assert.Empty(await db.OrderStatusHistories.ToListAsync());
    }

    [Theory]
    [InlineData(VehicleStatus.Maintenance)]
    [InlineData(VehicleStatus.Retired)]
    public async Task PickupUnavailableVehicle_DoesNotCreateHandoverOrPayment(VehicleStatus status)
    {
        await using var fixture = await BookingGuardSqlDatabase.CreateAsync();
        var pickup = VietnamTime.Today.AddHours(8);
        var orderId = await fixture.AddOrderAsync(RentalOrderStatus.Confirmed, pickup);
        await using var db = fixture.Open();
        var vehicle = await db.Vehicles.FindAsync(fixture.VehicleIds[0]);
        vehicle!.Status = status;
        await db.SaveChangesAsync();
        var result = await BookingGuardSqlDatabase.Booking(db).RecordPickupAsync(orderId, fixture.AdminId,
            new HandoverPickupVm { HandoverAt = pickup, VehicleCondition = "OK", DepositCollected = 2_000_000m });
        Assert.False(result.Success);
        Assert.Equal("VEHICLE_NOT_AVAILABLE", result.ErrorCode);
        Assert.Empty(await db.HandoverRecords.ToListAsync());
        Assert.Empty(await db.Payments.ToListAsync());
        Assert.Equal(RentalOrderStatus.Confirmed, (await db.RentalOrders.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task ReturnBeforeActualPickup_PreservesOrderDepositAndHistory()
    {
        await using var fixture = await BookingGuardSqlDatabase.CreateAsync();
        var pickup = VietnamTime.Today.AddDays(-1).AddHours(8);
        var orderId = await fixture.AddOrderAsync(RentalOrderStatus.InProgress, pickup, deposit: true);
        await using var db = fixture.Open();
        var result = await BookingGuardSqlDatabase.Booking(db).RecordReturnAndSettleAsync(orderId, fixture.AdminId,
            new HandoverReturnVm { ReturnActualAt = pickup.AddHours(-1), VehicleCondition = "OK", ConfirmIrreversible = true });
        Assert.False(result.Success);
        Assert.Equal("INVALID_RETURN_TIME", result.ErrorCode);
        Assert.Empty(await db.HandoverRecords.ToListAsync());
        Assert.Empty(await db.OrderStatusHistories.ToListAsync());
        Assert.Equal(PaymentType.Deposit, Assert.Single(await db.Payments.ToListAsync()).PaymentType);
        var order = await db.RentalOrders.AsNoTracking().SingleAsync();
        Assert.Equal(RentalOrderStatus.InProgress, order.Status);
        Assert.Null(order.ReturnActualAt);
    }

    [Fact]
    public async Task ConcurrentSettlementAndFullDepositRefund_NeverSpendDepositTwice()
    {
        await using var fixture = await BookingGuardSqlDatabase.CreateAsync();
        var pickup = VietnamTime.Today.AddDays(-2).AddHours(8);
        var orderId = await fixture.AddOrderAsync(RentalOrderStatus.InProgress, pickup, deposit: true);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var settleTask = Task.Run(async () =>
        {
            await using var db = fixture.Open();
            await gate.Task;
            return await BookingGuardSqlDatabase.Booking(db).RecordReturnAndSettleAsync(orderId, fixture.AdminId,
                new HandoverReturnVm { ReturnActualAt = pickup.AddDays(2), VehicleCondition = "OK", ConfirmIrreversible = true, UseDepositOffset = true });
        });
        var refundTask = Task.Run(async () =>
        {
            await using var db = fixture.Open();
            await gate.Task;
            return await new PaymentService(db, Options.Create(new RentalPolicyOptions())).AddPaymentAsync(orderId, fixture.AdminId,
                new CreatePaymentVm { PaymentType = PaymentType.DepositRefund, PaymentMethod = PaymentMethod.Cash, Amount = 2_000_000m });
        });
        gate.SetResult();
        var results = await Task.WhenAll(settleTask, refundTask);
        Assert.True(results[0].Success, results[0].Message);
        Assert.True(results[1].Success || results[1].ErrorCode == "INSUFFICIENT_DEPOSIT", results[1].Message);
        await using var verify = fixture.Open();
        var summary = await new PaymentService(verify, Options.Create(new RentalPolicyOptions())).GetOrderFinancialSummaryAsync(orderId);
        Assert.Equal(2_000_000m, summary.DepositRefunded + summary.DepositOffsetAmount);
        Assert.Equal(0m, summary.DepositHeld);
        Assert.Equal(300_000m, summary.NetRevenue);
        Assert.Single(await verify.HandoverRecords.Where(h => h.HandoverType == HandoverType.Return).ToListAsync());
        Assert.Equal(RentalOrderStatus.Completed, (await verify.RentalOrders.AsNoTracking().SingleAsync()).Status);
    }
}
