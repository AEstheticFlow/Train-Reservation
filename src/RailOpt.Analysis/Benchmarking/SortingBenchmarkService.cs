using System.Diagnostics;
using RailOpt.Analysis.DatasetGeneration;
using RailOpt.Analysis.Sorting;

namespace RailOpt.Analysis.Benchmarking;

public record BenchmarkResultDto(
    string AlgorithmName,
    int DatasetSize,
    DataDistribution Distribution,
    int MeasuredIterations,
    double AverageMs,
    double MinMs,
    double MaxMs,
    double StdDevMs,
    bool IsValidSortedOrder);

public sealed class SortingBenchmarkService
{
    public List<BenchmarkResultDto> RunSortingBenchmarks(
        IReadOnlyList<int> sizes,
        IReadOnlyList<DataDistribution> distributions,
        int warmupIterations = 1,
        int measuredIterations = 3)
    {
        var algorithms = new ISortAlgorithm[]
        {
            new MergeSortAlgorithm(),
            new RandomizedQuickSortAlgorithm()
        };

        Comparison<SyntheticTripRecord> comparison = (a, b) =>
        {
            var cmp = a.TicketPrice.CompareTo(b.TicketPrice);
            if (cmp != 0) return cmp;
            cmp = a.DepartureTime.CompareTo(b.DepartureTime);
            if (cmp != 0) return cmp;
            return string.Compare(a.TrainNumber, b.TrainNumber, StringComparison.Ordinal);
        };

        var results = new List<BenchmarkResultDto>();

        foreach (var size in sizes)
        {
            foreach (var dist in distributions)
            {
                // Generate dataset OUTSIDE timed section
                var baseDataset = SyntheticDatasetGenerator.GenerateTrips(size, dist);

                foreach (var algo in algorithms)
                {
                    // Warm-up
                    for (var w = 0; w < warmupIterations; w++)
                    {
                        var copy = new List<SyntheticTripRecord>(baseDataset);
                        algo.Sort(copy, comparison);
                    }

                    var timesMs = new List<double>(measuredIterations);
                    var allValid = true;

                    for (var m = 0; m < measuredIterations; m++)
                    {
                        var copy = new List<SyntheticTripRecord>(baseDataset);
                        var sw = Stopwatch.StartNew();
                        algo.Sort(copy, comparison);
                        sw.Stop();
                        timesMs.Add(sw.Elapsed.TotalMilliseconds);

                        if (!IsSorted(copy, comparison))
                        {
                            allValid = false;
                        }
                    }

                    var avg = timesMs.Average();
                    var min = timesMs.Min();
                    var max = timesMs.Max();
                    var variance = timesMs.Sum(t => Math.Pow(t - avg, 2)) / timesMs.Count;
                    var stdDev = Math.Sqrt(variance);

                    results.Add(new BenchmarkResultDto(
                        algo.Name,
                        size,
                        dist,
                        measuredIterations,
                        Math.Round(avg, 4),
                        Math.Round(min, 4),
                        Math.Round(max, 4),
                        Math.Round(stdDev, 4),
                        allValid));
                }
            }
        }

        return results;
    }

    private static bool IsSorted<T>(IReadOnlyList<T> list, Comparison<T> comparison)
    {
        for (var i = 1; i < list.Count; i++)
        {
            if (comparison(list[i - 1], list[i]) > 0)
                return false;
        }
        return true;
    }
}
