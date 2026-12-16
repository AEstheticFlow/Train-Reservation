using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RailOpt.Application.Services;
using RailOpt.Infrastructure.Seeders;

namespace RailOpt.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = DbSeeder.AdminRole)]
public class StationsController : Controller
{
    private readonly RailwayAdminService _adminService;

    public StationsController(RailwayAdminService adminService) => _adminService = adminService;

    public async Task<IActionResult> Index() =>
        View(await _adminService.GetAllStationsAsync());

    [HttpGet]
    public IActionResult Create() => View(new StationInputModel { IsActive = true });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StationInputModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            await _adminService.CreateStationAsync(model.Name, model.Code, model.City, model.IsActive);
            TempData["SuccessMessage"] = "Station created.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var s = await _adminService.GetStationByIdAsync(id);
        if (s is null) return NotFound();
        return View(new StationInputModel { Id = s.Id, Name = s.Name, Code = s.Code, City = s.City, IsActive = s.IsActive });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(StationInputModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            await _adminService.UpdateStationAsync(model.Id, model.Name, model.Code, model.City, model.IsActive);
            TempData["SuccessMessage"] = "Station updated.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        await _adminService.ToggleStationStatusAsync(id);
        TempData["SuccessMessage"] = "Station status updated.";
        return RedirectToAction(nameof(Index));
    }
}

public class StationInputModel
{
    public int Id { get; set; }
    [Required, StringLength(120)] public string Name { get; set; } = string.Empty;
    [Required, StringLength(20)] public string Code { get; set; } = string.Empty;
    [Required, StringLength(100)] public string City { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
