namespace RailOpt.Analysis.DatasetGeneration;

public enum DataDistribution
{
    Random = 1,
    AlreadySorted = 2,
    ReverseSorted = 3,
    NearlySorted = 4,
    DuplicateHeavy = 5
}

public record SyntheticTripRecord(
    string TrainNumber,
    DateTime DepartureTime,
    DateTime ArrivalTime,
    double DurationMinutes,
    decimal TicketPrice,
    int AvailableSeats);

public static class SyntheticDatasetGenerator
{
    public static readonly int[] RequiredSizes = [100, 1_000, 10_000, 100_000];

    public static List<SyntheticTripRecord> GenerateTrips(int size, DataDistribution distribution, int seed = 42)
    {
        if (size <= 0)
            throw new ArgumentOutOfRangeException(nameof(size), "Size must be positive.");

        var rng = new Random(seed);
        var baseDate = new DateTime(2026, 12, 20, 5, 0, 0);
        var list = new List<SyntheticTripRecord>(size);

        for (var i = 0; i < size; i++)
        {
            decimal price = distribution switch
            {
                DataDistribution.AlreadySorted => 50m + i * 0.25m,
                DataDistribution.ReverseSorted => 50m + (size - i) * 0.25m,
                DataDistribution.DuplicateHeavy => 50m + rng.Next(0, 10) * 15m,
                DataDistribution.NearlySorted => 50m + i * 0.25m,
                _ => Math.Round(50m + (decimal)rng.NextDouble() * 450m, 2)
            };

            var depOffset = rng.Next(0, 1440);
            var duration = 60 + rng.Next(0, 300);
            var dep = baseDate.AddMinutes(depOffset);

            list.Add(new SyntheticTripRecord(
                TrainNumber: $"SYN-{i + 1:D6}",
                DepartureTime: dep,
                ArrivalTime: dep.AddMinutes(duration),
                DurationMinutes: duration,
                TicketPrice: price,
                AvailableSeats: rng.Next(1, 180)));
        }

        if (distribution == DataDistribution.NearlySorted && size > 10)
        {
            var swaps = Math.Max(1, size / 50); // ~2% perturbed
            for (var s = 0; s < swaps; s++)
            {
                var a = rng.Next(0, size);
                var b = rng.Next(0, size);
                (list[a], list[b]) = (list[b], list[a]);
            }
        }

        return list;
    }
}
