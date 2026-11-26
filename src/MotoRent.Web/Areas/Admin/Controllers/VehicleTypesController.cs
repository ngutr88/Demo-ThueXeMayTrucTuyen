using Microsoft.AspNetCore.Mvc;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Vehicles;

namespace MotoRent.Web.Areas.Admin.Controllers;

public class VehicleTypesController : AdminBaseController
{
    private readonly IVehicleService _vehicleService;

    public VehicleTypesController(IVehicleService vehicleService)
    {
        _vehicleService = vehicleService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var items = await _vehicleService.GetVehicleTypesAsync(onlyActive: false);
        return View(items);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new VehicleTypeFormVm());
    }

    [HttpPost]
    public async Task<IActionResult> Create(VehicleTypeFormVm model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _vehicleService.CreateVehicleTypeAsync(model);
        if (!result.Success)
        {
            ModelState.AddModelError(nameof(model.Name), result.Message);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var vm = await _vehicleService.GetVehicleTypeForEditAsync(id);
        if (vm == null)
        {
            return NotFound();
        }

        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, VehicleTypeFormVm model)
    {
        model.Id = id;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _vehicleService.UpdateVehicleTypeAsync(model);
        if (!result.Success)
        {
            if (result.ErrorCode == "NOT_FOUND")
            {
                return NotFound();
            }

            ModelState.AddModelError(nameof(model.Name), result.Message);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _vehicleService.DeleteVehicleTypeAsync(id);
        if (result.Success)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Message;
        }

        return RedirectToAction(nameof(Index));
    }
}
