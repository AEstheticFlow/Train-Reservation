using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RailOpt.Application.Services;
using RailOpt.Domain.Enums;
using RailOpt.Domain.Rules;
using RailOpt.Infrastructure.Seeders;

namespace RailOpt.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = DbSeeder.AdminRole)]
public class TripsController : Controller
{
    private readonly RailwayAdminService _adminService;

    public TripsController(RailwayAdminService adminService) => _adminService = adminService;

    public async Task<IActionResult> Index() =>
        View(await _adminService.GetAllTripsAsync());

    public async Task<IActionResult> Details(int id)
    {
        var trip = await _adminService.GetTripWithSchedulesAsync(id);
        return trip is null ? NotFound() : View(trip);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewBag.Trains = await _adminService.GetAllTrainsAsync();
        ViewBag.Routes = await _adminService.GetAllRoutesAsync();
        return View(new TripCreateModel
        {
            DepartureDateTime = DateTime.Today.AddDays(1).AddHours(9),
            BaseSpeedKmh = 100m
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TripCreateModel model)
    {
        ViewBag.Trains = await _adminService.GetAllTrainsAsync();
        ViewBag.Routes = await _adminService.GetAllRoutesAsync();
        if (!ModelState.IsValid) return View(model);

        try
        {
            var trip = await _adminService.CreateTripAsync(model.TrainId, model.RouteId, model.DepartureDateTime, model.BaseSpeedKmh);
            TempData["SuccessMessage"] = "Trip created and schedule calculated.";
            return RedirectToAction(nameof(Details), new { id = trip.Id });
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
        var trip = await _adminService.GetTripWithSchedulesAsync(id);
        if (trip is null) return NotFound();

        return View(new TripEditModel
        {
            Id = trip.Id,
            TrainLabel = $"{trip.Train.TrainNumber} - {trip.Train.Name}",
            RouteLabel = $"{trip.Route.Code} - {trip.Route.Name}",
            DepartureDateTime = trip.DepartureDateTime,
            BaseSpeedKmh = trip.BaseSpeedKmh,
            Status = trip.Status,
            HasConfirmedBookings = trip.Bookings.Any(b => b.Status == BookingStatus.Confirmed)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(TripEditModel model)
    {
        if (!ModelState.IsValid) return View(model);

        try
        {
            await _adminService.UpdateTripScheduleAsync(model.Id, model.DepartureDateTime, model.BaseSpeedKmh, model.Status);
            TempData["SuccessMessage"] = "Trip updated.";
            return RedirectToAction(nameof(Details), new { id = model.Id });
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }
}

public class TripCreateModel
{
    [Required] public int TrainId { get; set; }
    [Required] public int RouteId { get; set; }
    [Required] public DateTime DepartureDateTime { get; set; }
    [Required, Range(10, 400)] public decimal BaseSpeedKmh { get; set; }
}

public class TripEditModel
{
    public int Id { get; set; }
    public string TrainLabel { get; set; } = string.Empty;
    public string RouteLabel { get; set; } = string.Empty;
    [Required] public DateTime DepartureDateTime { get; set; }
    [Required, Range(10, 400)] public decimal BaseSpeedKmh { get; set; }
    public TripStatus Status { get; set; }
    public bool HasConfirmedBookings { get; set; }
}
