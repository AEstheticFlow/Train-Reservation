using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RailOpt.Application.Interfaces;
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
    private readonly ITripBulkImportService _bulkImportService;
    private readonly IWebHostEnvironment _env;

    public TripsController(
        RailwayAdminService adminService,
        ITripBulkImportService bulkImportService,
        IWebHostEnvironment env)
    {
        _adminService = adminService;
        _bulkImportService = bulkImportService;
        _env = env;
    }

    public async Task<IActionResult> Index(int page = 1, string? search = null, DateTime? date = null)
    {
        var paged = await _adminService.GetTripsPagedAsync(page, pageSize: 50, search, date);
        ViewBag.Search = search;
        ViewBag.Date = date?.ToString("yyyy-MM-dd");

        var defaultCsvPath = ResolveDefaultCsvPath();
        ViewBag.DefaultCsvExists = System.IO.File.Exists(defaultCsvPath);
        ViewBag.DefaultCsvSizeMb = ViewBag.DefaultCsvExists
            ? Math.Round(new FileInfo(defaultCsvPath).Length / (1024.0 * 1024.0), 2)
            : 0.0;

        return View(paged);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportDefaultCsv()
    {
        var csvPath = ResolveDefaultCsvPath();
        if (!System.IO.File.Exists(csvPath))
        {
            TempData["ErrorMessage"] = $"Generated CSV file not found at {csvPath}. Run scripts/generate_100k_trips.py first.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            var result = await _bulkImportService.ImportTripsFromFileAsync(csvPath);
            TempData["SuccessMessage"] = $"Bulk imported {result.TripsImported:N0} trips and {result.SchedulesImported:N0} schedules in {result.ElapsedSeconds:N2}s (skipped {result.SkippedRows}).";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = $"Bulk import failed: {ex.Message}";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(100_000_000)]
    public async Task<IActionResult> UploadCsv(IFormFile? csvFile)
    {
        if (csvFile is null || csvFile.Length == 0)
        {
            TempData["ErrorMessage"] = "Please select a valid CSV file to upload.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            await using var stream = csvFile.OpenReadStream();
            var result = await _bulkImportService.ImportTripsFromCsvAsync(stream, csvFile.FileName);
            TempData["SuccessMessage"] = $"Imported {result.TripsImported:N0} trips and {result.SchedulesImported:N0} schedules from {result.SourceName} in {result.ElapsedSeconds:N2}s (skipped {result.SkippedRows}).";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = $"CSV upload failed: {ex.Message}";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearBulkTrips()
    {
        try
        {
            var deleted = await _bulkImportService.ClearUnbookedTripsBatchedAsync(keepRecentCount: 20);
            TempData["SuccessMessage"] = $"Removed {deleted:N0} unbooked bulk trips (booked trips and baseline seed trips preserved).";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = $"Failed to clear bulk trips: {ex.Message}";
        }

        return RedirectToAction(nameof(Index));
    }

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

    private string ResolveDefaultCsvPath()
    {
        // ContentRoot is src/RailOpt.Web; solution root is two levels up
        var solutionRoot = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "..", ".."));
        return Path.Combine(solutionRoot, "data", "railopt_100k_trips.csv");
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
