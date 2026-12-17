using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RailOpt.Infrastructure.Data;
using RailOpt.Infrastructure.Seeders;
using RailOpt.Visualization.Services;

namespace RailOpt.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = DbSeeder.AdminRole)]
public class VisualizationController : Controller
{
    private readonly RailwayVisualizationService _vizService;
    private readonly RailOptDbContext _db;

    public VisualizationController(RailwayVisualizationService vizService, RailOptDbContext db)
    {
        _vizService = vizService;
        _db = db;
    }

    public async Task<IActionResult> Index(int? tripId, int startSeq = 1, int endSeq = 2)
    {
        var trips = await _db.TrainTrips
            .AsNoTracking()
            .Include(t => t.Train)
            .Include(t => t.Route)
            .Where(t => t.DepartureDateTime >= DateTime.Today)
            .OrderBy(t => t.DepartureDateTime)
            .Take(100)
            .ToListAsync();

        if (trips.Count == 0)
        {
            trips = await _db.TrainTrips
                .AsNoTracking()
                .Include(t => t.Train)
                .Include(t => t.Route)
                .OrderByDescending(t => t.DepartureDateTime)
                .Take(100)
                .ToListAsync();
        }

        if (tripId.HasValue && trips.All(t => t.Id != tripId.Value))
        {
            var requested = await _db.TrainTrips
                .AsNoTracking()
                .Include(t => t.Train)
                .Include(t => t.Route)
                .FirstOrDefaultAsync(t => t.Id == tripId.Value);
            if (requested is not null)
                trips.Insert(0, requested);
        }

        var selectedTripId = tripId ?? trips.FirstOrDefault()?.Id ?? 0;

        ViewBag.Trips = trips;
        ViewBag.SelectedTripId = selectedTripId;
        ViewBag.StartSeq = startSeq;
        ViewBag.EndSeq = endSeq;
        ViewBag.NetworkGraph = await _vizService.GetNetworkGraphAsync();
        ViewBag.Simulation = selectedTripId > 0 ? await _vizService.GetTripSimulationAsync(selectedTripId) : null;
        ViewBag.Occupancy = selectedTripId > 0 ? await _vizService.GetSeatOccupancyAsync(selectedTripId, startSeq, endSeq) : null;

        return View();
    }
}
