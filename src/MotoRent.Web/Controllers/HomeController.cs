using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Data;
using MotoRent.Web.Services.Interfaces;

namespace MotoRent.Web.Controllers;

public class HomeController : Controller
{
    private readonly MotoRentDbContext _db;
    private readonly IVehicleService _vehicleService;

    public HomeController(MotoRentDbContext db, IVehicleService vehicleService)
    {
        _db = db;
        _vehicleService = vehicleService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var vm = await _vehicleService.GetHomeIndexDataAsync();
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Policies()
    {
        var faqs = await _db.PolicyFaqs
            .AsNoTracking()
            .Where(f => f.IsActive)
            .OrderBy(f => f.Category)
            .ThenBy(f => f.DisplayOrder)
            .ToListAsync();

        return View(faqs);
    }
}
