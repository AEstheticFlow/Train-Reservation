using RailOpt.Analysis.Benchmarking;
using RailOpt.Analysis.DatasetGeneration;
using RailOpt.Analysis.Optimization;
using RailOpt.Analysis.Selection;
using RailOpt.Analysis.Sorting;

namespace RailOpt.Analysis.Tests;

public class AlgorithmTests
{
    [Theory]
    [InlineData(SortingAlgorithmType.MergeSort)]
    [InlineData(SortingAlgorithmType.RandomizedQuickSort)]
    public void SortingAlgorithms_CorrectlySortDuplicatesAndReverseData(SortingAlgorithmType type)
    {
        ISortAlgorithm algo = type == SortingAlgorithmType.MergeSort
            ? new MergeSortAlgorithm()
            : new RandomizedQuickSortAlgorithm(seed: 123);

        var data = new List<int> { 42, 5, 17, 5, 99, 1, 17, 42, 0, -3 };
        var expected = new List<int> { -3, 0, 1, 5, 5, 17, 17, 42, 42, 99 };

        algo.Sort(data, (a, b) => a.CompareTo(b));

        Assert.Equal(expected, data);
    }

    [Fact]
    public void MergeSort_PreservesStabilityForEqualKeys()
    {
        var sorter = new MergeSortAlgorithm();
        var items = new List<(int Price, string Id)>
        {
            (100, "First"),
            (50, "Cheapest"),
            (100, "Second"),
            (100, "Third")
        };

        sorter.Sort(items, (a, b) => a.Price.CompareTo(b.Price));

        Assert.Equal("Cheapest", items[0].Id);
        Assert.Equal("First", items[1].Id);
        Assert.Equal("Second", items[2].Id);
        Assert.Equal("Third", items[3].Id);
    }

    [Fact]
    public void QuickSelect_FindsKthAndMedianWithDuplicatesAndValidatesBounds()
    {
        var qs = new QuickSelectAlgorithm(seed: 7);
        var prices = new List<decimal> { 120m, 45m, 80m, 45m, 200m, 80m };

        Assert.Equal(45m, qs.SelectKth(prices, 1, (a, b) => a.CompareTo(b)));
        Assert.Equal(45m, qs.SelectKth(prices, 2, (a, b) => a.CompareTo(b)));
        Assert.Equal(80m, qs.SelectKth(prices, 3, (a, b) => a.CompareTo(b)));
        Assert.Equal(200m, qs.SelectKth(prices, 6, (a, b) => a.CompareTo(b)));
        Assert.Equal(80m, qs.FindMedian(prices));

        Assert.Throws<ArgumentOutOfRangeException>(() => qs.SelectKth(prices, 0, (a, b) => a.CompareTo(b)));
        Assert.Throws<ArgumentOutOfRangeException>(() => qs.SelectKth(prices, 7, (a, b) => a.CompareTo(b)));
        Assert.Throws<ArgumentException>(() => qs.SelectKth(Array.Empty<decimal>(), 1, (a, b) => a.CompareTo(b)));
    }

    [Fact]
    public void KnapsackSolver_ComputesOptimalRevenueAndReconstructsSelection()
    {
        var solver = new KnapsackSolver();
        var requests = new List<KnapsackRequest>
        {
            new("R1", 2, 100m),
            new("R2", 3, 180m),
            new("R3", 4, 220m),
            new("R4", 5, 250m)
        };

        var result = solver.Solve(requests, capacity: 7, includeDpTable: true);

        Assert.Equal(400m, result.MaxRevenue); // R2 (3, 180) + R3 (4, 220) = 400
        Assert.Equal(7, result.UsedCapacity);
        Assert.Equal(0, result.RemainingCapacity);
        Assert.Equal(new[] { "R2", "R3" }, result.SelectedRequests.Select(r => r.RequestId).ToArray());
        Assert.NotNull(result.DpTable);
    }

    [Fact]
    public void SortingBenchmarkService_RunsAndValidatesOutput()
    {
        var benchmark = new SortingBenchmarkService();
        var results = benchmark.RunSortingBenchmarks(
            sizes: [100, 1000],
            distributions: [DataDistribution.Random, DataDistribution.ReverseSorted],
            warmupIterations: 1,
            measuredIterations: 2);

        Assert.Equal(8, results.Count);
        Assert.All(results, r => Assert.True(r.IsValidSortedOrder));
    }
}
