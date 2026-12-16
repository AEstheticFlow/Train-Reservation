namespace RailOpt.Analysis.Optimization;

public record KnapsackRequest(string RequestId, int SeatsRequired, decimal ExpectedRevenue);

public record KnapsackResult(
    decimal MaxRevenue,
    int TotalCapacity,
    int UsedCapacity,
    int RemainingCapacity,
    IReadOnlyList<KnapsackRequest> SelectedRequests,
    decimal[,]? DpTable);

/// <summary>
/// Classical 0/1 Knapsack Dynamic Programming solver for railway segment revenue optimization.
/// Time Complexity: O(n * W), Space Complexity: O(n * W).
/// </summary>
public sealed class KnapsackSolver
{
    public KnapsackResult Solve(IReadOnlyList<KnapsackRequest> requests, int capacity, bool includeDpTable = false)
    {
        ArgumentNullException.ThrowIfNull(requests);
        if (capacity < 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity cannot be negative.");

        var n = requests.Count;
        var dp = new decimal[n + 1, capacity + 1];

        for (var i = 1; i <= n; i++)
        {
            var req = requests[i - 1];
            if (req.SeatsRequired < 0)
                throw new ArgumentException($"Request {req.RequestId} has negative seat count.", nameof(requests));

            for (var w = 0; w <= capacity; w++)
            {
                if (req.SeatsRequired > w)
                {
                    dp[i, w] = dp[i - 1, w];
                }
                else
                {
                    var without = dp[i - 1, w];
                    var with = req.ExpectedRevenue + dp[i - 1, w - req.SeatsRequired];
                    dp[i, w] = with > without ? with : without;
                }
            }
        }

        // Reconstruct selected requests
        var selected = new List<KnapsackRequest>();
        var remainingW = capacity;
        for (var i = n; i >= 1; i--)
        {
            if (dp[i, remainingW] != dp[i - 1, remainingW])
            {
                var req = requests[i - 1];
                selected.Add(req);
                remainingW -= req.SeatsRequired;
            }
        }

        selected.Reverse();
        var usedCapacity = selected.Sum(r => r.SeatsRequired);

        return new KnapsackResult(
            MaxRevenue: dp[n, capacity],
            TotalCapacity: capacity,
            UsedCapacity: usedCapacity,
            RemainingCapacity: capacity - usedCapacity,
            SelectedRequests: selected,
            DpTable: includeDpTable ? dp : null);
    }
}
