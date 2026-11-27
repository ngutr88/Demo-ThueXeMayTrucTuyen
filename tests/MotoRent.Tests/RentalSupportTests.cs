using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Services.Implementations;

namespace MotoRent.Tests;

public class RentalSupportTests
{
    [Fact]
    public async Task LocationRequiresOwnerAndRetainsOnlyLatestUntilSettlement()
    {
        await using var fixture = await BookingGuardSqlDatabase.CreateAsync();
        var pickup = VietnamTime.Today.AddDays(-2).AddHours(8);
        var active = await fixture.AddOrderAsync(RentalOrderStatus.InProgress, pickup, deposit:true);
        await using var db = fixture.Open();
        var controller = new MotoRent.Web.Controllers.RentalSupportController(db, new RentalSupportService(db));
        void SignIn(int actor) => controller.ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(new[]{ new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, actor.ToString()) }, "Test")) }
        };
        SignIn(fixture.AdminId);
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await controller.Location(active, new(21,105,12)));
        SignIn(fixture.CustomerId);
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestResult>(await controller.Location(active, new(91,105,12)));
        Assert.IsType<Microsoft.AspNetCore.Mvc.NoContentResult>(await controller.Location(active, new(21,105,12)));
        Assert.IsType<Microsoft.AspNetCore.Mvc.NoContentResult>(await controller.Location(active, new(22,106,10)));
        Assert.Equal(22, (await db.SharedRentalLocations.SingleAsync()).Latitude);
        var settled = await BookingGuardSqlDatabase.Booking(db).RecordReturnAndSettleAsync(active, fixture.AdminId, new() { ReturnActualAt = pickup.AddDays(2), VehicleCondition = "OK", ConfirmIrreversible = true, UseDepositOffset = true });
        Assert.True(settled.Success, settled.Message);
        Assert.Empty(await db.SharedRentalLocations.ToListAsync());
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await controller.Location(active, new(21,105,12)));
    }
    [Fact]
    public async Task ReminderIsUniqueAndOnlyTargetsActiveOrders()
    {
        await using var fixture = await BookingGuardSqlDatabase.CreateAsync();
        var pickup = VietnamTime.Now.AddDays(-2).AddMinutes(45);
        var active = await fixture.AddOrderAsync(RentalOrderStatus.InProgress, pickup);
        await fixture.AddOrderAsync(RentalOrderStatus.Completed, pickup, 1);
        await using var db = fixture.Open();
        var service = new RentalSupportService(db);
        await service.NotifyDue(); await service.NotifyDue();
        Assert.Equal(active, (await db.RentalReminders.SingleAsync()).RentalOrderId);
    }
    [Fact]
    public async Task ExtensionChecksOwnerAndOverlapBeforeChangingPrice()
    {
        await using var fixture = await BookingGuardSqlDatabase.CreateAsync();
        var tomorrow = VietnamTime.Today.AddDays(1).AddHours(8);
        var active = await fixture.AddOrderAsync(RentalOrderStatus.InProgress, tomorrow.AddDays(-2));
        var next = await fixture.AddOrderAsync(RentalOrderStatus.Confirmed, tomorrow.AddHours(2));
        await using var db = fixture.Open();
        var service = new RentalSupportService(db);
        var proposed = tomorrow.AddHours(3);
        Assert.NotNull(await service.Request(active, fixture.AdminId, proposed));
        Assert.Null(await service.Request(active, fixture.CustomerId, proposed));
        Assert.NotNull(await service.Request(active, fixture.CustomerId, proposed));
        var req = await db.RentalExtensionRequests.SingleAsync();
        Assert.NotNull(await service.Review(active, req.Id, fixture.AdminId, true));
        Assert.Equal(tomorrow, (await db.RentalOrders.FindAsync(active))!.ReturnExpectedAt);
        Assert.Null(await service.Review(active, req.Id, fixture.AdminId, false));
        Assert.Null(await service.Request(active, fixture.CustomerId, tomorrow.AddHours(2)));
        var second = await db.RentalExtensionRequests.OrderByDescending(r => r.Id).FirstAsync();
        Assert.Null(await service.Review(active, second.Id, fixture.AdminId, true));
        var updated = await db.RentalOrders.AsNoTracking().SingleAsync(o => o.Id == active);
        Assert.Equal(3, updated.RentalDays);
        Assert.Equal(450000m, updated.ExpectedRentalAmount);
        Assert.NotNull(await service.Review(active, second.Id, fixture.AdminId, true));
        Assert.Equal(RentalOrderStatus.Confirmed, (await db.RentalOrders.FindAsync(next))!.Status);
    }
}
