using Microsoft.AspNetCore.Mvc;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Vehicles;

namespace MotoRent.Web.Areas.Admin.Controllers;

public class VehiclesController : AdminBaseController
{
    private readonly IVehicleService _vehicleService;

    public VehiclesController(IVehicleService vehicleService)
    {
        _vehicleService = vehicleService;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] AdminVehicleFilterVm filter)
    {
        var result = await _vehicleService.GetAdminVehiclesAsync(filter);
        return View(result);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var types = await _vehicleService.GetVehicleTypesAsync(onlyActive: false);
        ViewBag.VehicleTypes = types;

        var defaultType = types.FirstOrDefault();
        return View(new VehicleFormVm
        {
            VehicleTypeId = defaultType?.Id ?? 0,
            DepositAmount = defaultType?.DefaultDeposit ?? 1_500_000m,
            PresetImageUrl = "/uploads/vehicles/scooter.svg"
        });
    }

    [HttpPost]
    public async Task<IActionResult> Create(VehicleFormVm model)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.VehicleTypes = await _vehicleService.GetVehicleTypesAsync(onlyActive: false);
            return View(model);
        }

        var result = await _vehicleService.CreateVehicleAsync(model);
        if (!result.Success)
        {
            ApplyServiceErrorToModelState(result.ErrorCode, result.Message);
            ViewBag.VehicleTypes = await _vehicleService.GetVehicleTypesAsync(onlyActive: false);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var vm = await _vehicleService.GetVehicleForEditAsync(id);
        if (vm == null)
        {
            return NotFound();
        }

        ViewBag.VehicleTypes = await _vehicleService.GetVehicleTypesAsync(onlyActive: false);
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, VehicleFormVm model)
    {
        model.Id = id;
        if (!ModelState.IsValid)
        {
            ViewBag.VehicleTypes = await _vehicleService.GetVehicleTypesAsync(onlyActive: false);
            return View(model);
        }

        var result = await _vehicleService.UpdateVehicleAsync(model);
        if (!result.Success)
        {
            if (result.ErrorCode == "NOT_FOUND")
            {
                return NotFound();
            }

            ApplyServiceErrorToModelState(result.ErrorCode, result.Message);
            ViewBag.VehicleTypes = await _vehicleService.GetVehicleTypesAsync(onlyActive: false);
            return View(model);
        }

        if (result.Message.Contains("CẢNH BÁO:", StringComparison.Ordinal))
        {
            TempData["WarningMessage"] = result.Message;
        }
        else
        {
            TempData["SuccessMessage"] = result.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ChangeStatus(int id, VehicleStatus newStatus, string? returnUrl = null)
    {
        var result = await _vehicleService.ChangeVehicleStatusAsync(id, newStatus);
        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.Message;
        }
        else if (result.Message.Contains("CẢNH BÁO:", StringComparison.Ordinal))
        {
            TempData["WarningMessage"] = result.Message;
        }
        else
        {
            TempData["SuccessMessage"] = result.Message;
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _vehicleService.DeleteVehicleAsync(id);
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

    private void ApplyServiceErrorToModelState(string? errorCode, string message)
    {
        switch (errorCode)
        {
            case "DUPLICATE_PLATE":
                ModelState.AddModelError(nameof(VehicleFormVm.LicensePlate), message);
                break;
            case "IMAGE_TOO_LARGE":
            case "INVALID_IMAGE_TYPE":
                ModelState.AddModelError(nameof(VehicleFormVm.ImageFile), message);
                break;
            case "INVALID_TYPE":
                ModelState.AddModelError(nameof(VehicleFormVm.VehicleTypeId), message);
                break;
            default:
                ModelState.AddModelError(string.Empty, message);
                break;
        }
    }
}
