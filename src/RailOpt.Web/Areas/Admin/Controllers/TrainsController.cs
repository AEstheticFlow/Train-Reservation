using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using RailOpt.Application.Options;
using RailOpt.Application.Services;
using RailOpt.Domain.Rules;
using RailOpt.Infrastructure.Seeders;

namespace RailOpt.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = DbSeeder.AdminRole)]
public class TrainsController : Controller
{
    private readonly RailwayAdminService _adminService;
    private readonly RailOptSettings _settings;

    public TrainsController(RailwayAdminService adminService, IOptions<RailOptSettings> settings)
    {
        _adminService = adminService;
        _settings = settings.Value;
    }

    public async Task<IActionResult> Index() =>
        View(await _adminService.GetAllTrainsAsync());

    public async Task<IActionResult> Details(int id)
    {
        var train = await _adminService.GetTrainWithLayoutAsync(id);
        return train is null ? NotFound() : View(train);
    }

    [HttpGet]
    public IActionResult Create() =>
        View(new TrainInputModel { InitialCarriages = 3, CarriageCapacity = _settings.DefaultCarriageCapacity, IsActive = true });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TrainInputModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            var train = await _adminService.CreateTrainAsync(model.TrainNumber, model.Name, model.Description, model.InitialCarriages, model.CarriageCapacity, model.IsActive);
            TempData["SuccessMessage"] = $"Train {train.TrainNumber} created with global seat numbering.";
            return RedirectToAction(nameof(Details), new { id = train.Id });
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCarriage(int trainId, int? capacity)
    {
        try
        {
            await _adminService.AddCarriageToTrainAsync(trainId, capacity);
            TempData["SuccessMessage"] = "Carriage added with global sequential seat numbers.";
        }
        catch (DomainException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }
        return RedirectToAction(nameof(Details), new { id = trainId });
    }
}

public class TrainInputModel
{
    [Required, StringLength(30)] public string TrainNumber { get; set; } = string.Empty;
    [Required, StringLength(120)] public string Name { get; set; } = string.Empty;
    [StringLength(500)] public string? Description { get; set; }
    [Range(1, 30)] public int InitialCarriages { get; set; } = 3;
    [Range(4, 120)] public int CarriageCapacity { get; set; } = 60;
    public bool IsActive { get; set; } = true;
}
