using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RailOpt.Application.DTOs;
using RailOpt.Application.Services;
using RailOpt.Domain.Rules;
using RailOpt.Infrastructure.Seeders;

namespace RailOpt.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = DbSeeder.AdminRole)]
public class RoutesController : Controller
{
    private readonly RailwayAdminService _adminService;

    public RoutesController(RailwayAdminService adminService) => _adminService = adminService;

    public async Task<IActionResult> Index() =>
        View(await _adminService.GetAllRoutesAsync());

    public async Task<IActionResult> Details(int id)
    {
        var route = await _adminService.GetRouteWithStationsAsync(id);
        return route is null ? NotFound() : View(route);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewBag.Stations = await _adminService.GetAllStationsAsync();
        return View(new RouteInputModel
        {
            IsActive = true,
            Stations = new List<RouteStationRowModel>
            {
                new() { DistanceFromPreviousKm = 0, StopDurationMinutes = 0 },
                new() { DistanceFromPreviousKm = 50, StopDurationMinutes = 0 }
            }
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RouteInputModel model)
    {
        ViewBag.Stations = await _adminService.GetAllStationsAsync();
        if (!ModelState.IsValid) return View(model);

        try
        {
            var inputs = model.Stations.Select((s, idx) =>
                new RouteStationInputDto(s.StationId, idx + 1, s.DistanceFromPreviousKm, s.StopDurationMinutes)).ToList();

            await _adminService.CreateRouteAsync(model.Name, model.Code, model.Description, model.IsActive, inputs);
            TempData["SuccessMessage"] = "Route created.";
            return RedirectToAction(nameof(Index));
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var route = await _adminService.GetRouteWithStationsAsync(id);
        if (route is null) return NotFound();

        ViewBag.Stations = await _adminService.GetAllStationsAsync();
        return View(new RouteInputModel
        {
            Id = route.Id,
            Name = route.Name,
            Code = route.Code,
            Description = route.Description,
            IsActive = route.IsActive,
            Stations = route.RouteStations.OrderBy(rs => rs.Sequence).Select(rs => new RouteStationRowModel
            {
                StationId = rs.StationId,
                DistanceFromPreviousKm = rs.DistanceFromPreviousKm,
                StopDurationMinutes = rs.StopDurationMinutes
            }).ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(RouteInputModel model)
    {
        ViewBag.Stations = await _adminService.GetAllStationsAsync();
        if (!ModelState.IsValid) return View(model);

        try
        {
            var inputs = model.Stations.Select((s, idx) =>
                new RouteStationInputDto(s.StationId, idx + 1, s.DistanceFromPreviousKm, s.StopDurationMinutes)).ToList();

            await _adminService.UpdateRouteAsync(model.Id, model.Name, model.Code, model.Description, model.IsActive, inputs);
            TempData["SuccessMessage"] = "Route updated.";
            return RedirectToAction(nameof(Index));
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }
}

public class RouteInputModel
{
    public int Id { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = string.Empty;
    [Required, StringLength(30)] public string Code { get; set; } = string.Empty;
    [StringLength(500)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public List<RouteStationRowModel> Stations { get; set; } = new();
}

public class RouteStationRowModel
{
    [Required] public int StationId { get; set; }
    public decimal DistanceFromPreviousKm { get; set; }
    public int StopDurationMinutes { get; set; }
}
