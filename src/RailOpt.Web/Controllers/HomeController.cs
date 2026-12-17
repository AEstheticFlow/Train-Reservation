using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RailOpt.Analysis.Sorting;
using RailOpt.Application.DTOs;
using RailOpt.Application.Services;
using RailOpt.Domain.Enums;
using RailOpt.Domain.Rules;
using RailOpt.Infrastructure.Data;
using RailOpt.Web.Models;
using RailOpt.Web.ViewModels;

namespace RailOpt.Web.Controllers;

public class HomeController : Controller
{
    private readonly RailOptDbContext _db;
    private readonly TripSearchService _searchService;

    public HomeController(RailOptDbContext db, TripSearchService searchService)
    {
        _db = db;
        _searchService = searchService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var stations = await _db.Stations.Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync();
        var model = new SearchTripsViewModel
        {
            Stations = stations,
            SourceStationId = stations.FirstOrDefault(s => s.Code == "CAI")?.Id ?? stations.FirstOrDefault()?.Id ?? 0,
            DestinationStationId = stations.FirstOrDefault(s => s.Code == "ALX")?.Id ?? stations.Skip(1).FirstOrDefault()?.Id ?? 0,
            TravelDate = DateTime.Today.AddDays(1),
            SeatCount = 1,
            IncludeTransfers = true,
            ActiveRoutesCount = await _db.Routes.CountAsync(r => r.IsActive),
            UpcomingTripsCount = await _db.TrainTrips.CountAsync(t => t.Status != TripStatus.Cancelled && t.DepartureDateTime >= DateTime.Today)
        };
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Search(SearchTripsViewModel model)
    {
        model.Stations = await _db.Stations.Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync();
        model.ActiveRoutesCount = await _db.Routes.CountAsync(r => r.IsActive);
        model.UpcomingTripsCount = await _db.TrainTrips.CountAsync(t => t.Status != TripStatus.Cancelled && t.DepartureDateTime >= DateTime.Today);

        if (!ModelState.IsValid)
            return View("Index", model);

        try
        {
            var results = await _searchService.SearchTripsAsync(
                model.SourceStationId,
                model.DestinationStationId,
                model.TravelDate,
                model.SeatCount);

            var transfers = model.IncludeTransfers
                ? await _searchService.SearchTransferJourneysAsync(
                    model.SourceStationId,
                    model.DestinationStationId,
                    model.TravelDate,
                    model.SeatCount)
                : new List<TransferJourneyResultDto>();

            ISortAlgorithm sorter = model.SortAlgorithm == SortingAlgorithmType.RandomizedQuickSort
                ? new RandomizedQuickSortAlgorithm()
                : new MergeSortAlgorithm();

            var comparison = BuildComparison(model.SortCriterion);
            var transferComparison = BuildTransferComparison(model.SortCriterion);

            var sw = Stopwatch.StartNew();
            sorter.Sort(results, comparison);
            sorter.Sort(transfers, transferComparison);
            sw.Stop();

            model.Results = results;
            model.TransferResults = transfers;
            model.SortElapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 4);
            model.AppliedAlgorithmName = sorter.Name;
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
        }

        return View("Index", model);
    }

    private static Comparison<TripSearchResultDto> BuildComparison(SortCriterion criterion) => (a, b) =>
    {
        var cmp = criterion switch
        {
            SortCriterion.EarliestDeparture => a.DepartureTime.CompareTo(b.DepartureTime),
            SortCriterion.EarliestArrival => a.ArrivalTime.CompareTo(b.ArrivalTime),
            SortCriterion.ShortestDuration => a.DurationMinutes.CompareTo(b.DurationMinutes),
            SortCriterion.LowestPrice => a.TicketPrice.CompareTo(b.TicketPrice),
            SortCriterion.MostAvailableSeats => b.AvailableSeats.CompareTo(a.AvailableSeats), // Descending
            _ => a.DepartureTime.CompareTo(b.DepartureTime)
        };

        if (cmp != 0) return cmp;
        cmp = a.DepartureTime.CompareTo(b.DepartureTime);
        if (cmp != 0) return cmp;
        return string.Compare(a.TrainNumber, b.TrainNumber, StringComparison.Ordinal);
    };

    private static Comparison<TransferJourneyResultDto> BuildTransferComparison(SortCriterion criterion) => (a, b) =>
    {
        var cmp = criterion switch
        {
            SortCriterion.EarliestDeparture => a.Leg1.DepartureTime.CompareTo(b.Leg1.DepartureTime),
            SortCriterion.EarliestArrival => a.Leg2.ArrivalTime.CompareTo(b.Leg2.ArrivalTime),
            SortCriterion.ShortestDuration => a.TotalDurationMinutes.CompareTo(b.TotalDurationMinutes),
            SortCriterion.LowestPrice => a.TotalPrice.CompareTo(b.TotalPrice),
            SortCriterion.MostAvailableSeats => b.MinAvailableSeats.CompareTo(a.MinAvailableSeats),
            _ => a.Leg1.DepartureTime.CompareTo(b.Leg1.DepartureTime)
        };

        if (cmp != 0) return cmp;
        cmp = a.Leg1.DepartureTime.CompareTo(b.Leg1.DepartureTime);
        if (cmp != 0) return cmp;
        return string.Compare(a.Leg1.TrainNumber, b.Leg1.TrainNumber, StringComparison.Ordinal);
    };

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
