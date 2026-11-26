using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Data;

namespace MotoRent.Web.Controllers;

public class HomeController : Controller
{
    private readonly MotoRentDbContext _db;

    public HomeController(MotoRentDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var vehicleTypes = await _db.VehicleTypes
            .AsNoTracking()
            .Where(vt => vt.IsActive)
            .OrderBy(vt => vt.Id)
            .ToListAsync();

        return View(vehicleTypes);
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
