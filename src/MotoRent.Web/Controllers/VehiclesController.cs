using Microsoft.AspNetCore.Mvc;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Vehicles;

namespace MotoRent.Web.Controllers;

public class VehiclesController : Controller
{
    private readonly IVehicleService _vehicleService;

    public VehiclesController(IVehicleService vehicleService)
    {
        _vehicleService = vehicleService;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] VehicleFilterVm filter)
    {
        var result = await _vehicleService.GetCatalogAsync(filter);
        return View(result);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, DateTime? pickupAt = null, DateTime? returnAt = null)
    {
        bool canViewFullPlate = User.Identity?.IsAuthenticated == true &&
                                User.IsInRole(nameof(UserRole.Admin));

        var vm = await _vehicleService.GetVehicleDetailAsync(id, pickupAt, returnAt, canViewFullPlate);
        if (vm == null)
        {
            return NotFound();
        }

        return View(vm);
    }
}
