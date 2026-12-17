using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RailOpt.Analysis.Benchmarking;
using RailOpt.Analysis.DatasetGeneration;
using RailOpt.Analysis.Optimization;
using RailOpt.Analysis.Selection;
using RailOpt.Domain.Enums;
using RailOpt.Infrastructure.Data;
using RailOpt.Infrastructure.Seeders;

namespace RailOpt.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = DbSeeder.AdminRole)]
public class AnalysisController : Controller
{
    private readonly SortingBenchmarkService _benchmarkService;
    private readonly QuickSelectAlgorithm _quickSelect;
    private readonly KnapsackSolver _knapsack;
    private readonly RailOptDbContext _db;

    public AnalysisController(
        SortingBenchmarkService benchmarkService,
        QuickSelectAlgorithm quickSelect,
        KnapsackSolver knapsack,
        RailOptDbContext db)
    {
        _benchmarkService = benchmarkService;
        _quickSelect = quickSelect;
        _knapsack = knapsack;
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int k = 1, int knapsackCapacity = 10)
    {
        ViewBag.Benchmarks = _benchmarkService.RunSortingBenchmarks(
            sizes: [100, 1000, 10_000],
            distributions: [DataDistribution.Random, DataDistribution.AlreadySorted, DataDistribution.ReverseSorted, DataDistribution.NearlySorted, DataDistribution.DuplicateHeavy],
            warmupIterations: 1,
            measuredIterations: 2);

        await PopulateSelectionAndKnapsackAsync(k, knapsackCapacity);
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RunFullBenchmark(int k = 1, int knapsackCapacity = 10, bool include100k = true)
    {
        var sizes = include100k
            ? SyntheticDatasetGenerator.RequiredSizes
            : new[] { 100, 1_000, 10_000 };

        ViewBag.Benchmarks = _benchmarkService.RunSortingBenchmarks(
            sizes: sizes,
            distributions: Enum.GetValues<DataDistribution>(),
            warmupIterations: 1,
            measuredIterations: 3);

        ViewBag.Include100k = include100k;
        await PopulateSelectionAndKnapsackAsync(k, knapsackCapacity);
        return View("Index");
    }

    private async Task PopulateSelectionAndKnapsackAsync(int k, int knapsackCapacity)
    {
        var synthetic = SyntheticDatasetGenerator.GenerateTrips(50, DataDistribution.Random, seed: 99);
        var safeK = Math.Clamp(k, 1, synthetic.Count);

        var prices = synthetic.Select(t => t.TicketPrice).ToList();
        var kthCheapest = _quickSelect.SelectKth(synthetic, safeK, (a, b) => a.TicketPrice.CompareTo(b.TicketPrice));
        var medianPrice = _quickSelect.FindMedian(prices);
        var kthEarliest = _quickSelect.SelectKth(synthetic, safeK, (a, b) => a.ArrivalTime.CompareTo(b.ArrivalTime));

        var bookingTotals = await _db.Bookings
            .Where(b => b.Status == BookingStatus.Confirmed)
            .Select(b => b.TotalPrice)
            .ToListAsync();

        decimal? kthMostProfitable = null;
        if (bookingTotals.Count > 0)
        {
            var bk = Math.Clamp(k, 1, bookingTotals.Count);
            kthMostProfitable = _quickSelect.SelectKth(bookingTotals, bk, (a, b) => b.CompareTo(a));
        }

        ViewBag.K = safeK;
        ViewBag.KthCheapest = kthCheapest;
        ViewBag.MedianPrice = medianPrice;
        ViewBag.KthEarliest = kthEarliest;
        ViewBag.KthMostProfitable = kthMostProfitable;

        // 0/1 Knapsack candidate requests
        var requests = new List<KnapsackRequest>
        {
            new("REQ-101", 2, 180m),
            new("REQ-102", 4, 340m),
            new("REQ-103", 3, 270m),
            new("REQ-104", 5, 420m),
            new("REQ-105", 1, 95m),
            new("REQ-106", 6, 510m)
        };
        var cap = Math.Clamp(knapsackCapacity, 1, 30);
        var knapsackResult = _knapsack.Solve(requests, cap, includeDpTable: true);

        // Trace optimal backtracking cells (i, w) in DP table for visual highlighting
        var pathCells = new HashSet<string>();
        if (knapsackResult.DpTable is not null)
        {
            var remW = cap;
            for (var i = requests.Count; i >= 1; i--)
            {
                pathCells.Add($"{i},{remW}");
                if (knapsackResult.DpTable[i, remW] != knapsackResult.DpTable[i - 1, remW])
                {
                    remW -= requests[i - 1].SeatsRequired;
                }
            }
            pathCells.Add($"0,{remW}");
        }

        ViewBag.KnapsackRequests = requests;
        ViewBag.KnapsackResult = knapsackResult;
        ViewBag.KnapsackCapacity = cap;
        ViewBag.KnapsackPathCells = pathCells;
    }
}
