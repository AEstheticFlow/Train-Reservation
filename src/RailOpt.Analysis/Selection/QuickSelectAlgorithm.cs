namespace RailOpt.Analysis.Selection;

/// <summary>
/// Randomized Quickselect with 3-way partitioning for duplicate-safe O(n) expected selection.
/// Convention: k is 1-based (k = 1 returns the minimum element according to <paramref name="comparison"/>).
/// </summary>
public sealed class QuickSelectAlgorithm
{
    private readonly Random _random;

    public QuickSelectAlgorithm(int? seed = null)
    {
        _random = seed.HasValue ? new Random(seed.Value) : Random.Shared;
    }

    public T SelectKth<T>(IReadOnlyList<T> source, int k, Comparison<T> comparison)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(comparison);

        if (source.Count == 0)
            throw new ArgumentException("Dataset cannot be empty.", nameof(source));
        if (k < 1 || k > source.Count)
            throw new ArgumentOutOfRangeException(nameof(k), $"k must be between 1 and {source.Count}.");

        var working = new T[source.Count];
        for (var idx = 0; idx < source.Count; idx++)
        {
            working[idx] = source[idx];
        }

        var targetIndex = k - 1;
        var low = 0;
        var high = working.Length - 1;

        while (low <= high)
        {
            var pivotIndex = _random.Next(low, high + 1);
            var pivot = working[pivotIndex];

            var lt = low;
            var i = low;
            var gt = high;

            while (i <= gt)
            {
                var cmp = comparison(working[i], pivot);
                if (cmp < 0)
                {
                    (working[lt], working[i]) = (working[i], working[lt]);
                    lt++;
                    i++;
                }
                else if (cmp > 0)
                {
                    (working[i], working[gt]) = (working[gt], working[i]);
                    gt--;
                }
                else
                {
                    i++;
                }
            }

            if (targetIndex < lt)
            {
                high = lt - 1;
            }
            else if (targetIndex > gt)
            {
                low = gt + 1;
            }
            else
            {
                return working[targetIndex];
            }
        }

        return working[targetIndex];
    }

    public decimal FindMedian(IReadOnlyList<decimal> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
            throw new ArgumentException("Dataset cannot be empty.", nameof(values));

        var n = values.Count;
        if (n % 2 == 1)
        {
            return SelectKth(values, (n + 1) / 2, (a, b) => a.CompareTo(b));
        }

        var lowerMid = SelectKth(values, n / 2, (a, b) => a.CompareTo(b));
        var upperMid = SelectKth(values, (n / 2) + 1, (a, b) => a.CompareTo(b));
        return (lowerMid + upperMid) / 2m;
    }
}
