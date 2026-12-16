namespace RailOpt.Analysis.Sorting;

/// <summary>
/// In-place Randomized QuickSort using 3-way partitioning (Dutch National Flag) to handle duplicates efficiently.
/// Expected time: O(n log n); Worst-case time: O(n^2).
/// </summary>
public sealed class RandomizedQuickSortAlgorithm : ISortAlgorithm
{
    private readonly Random _random;

    public string Name => "Randomized QuickSort";

    public RandomizedQuickSortAlgorithm(int? seed = null)
    {
        _random = seed.HasValue ? new Random(seed.Value) : Random.Shared;
    }

    public void Sort<T>(IList<T> items, Comparison<T> comparison)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(comparison);

        if (items.Count <= 1)
            return;

        QuickSortRange(items, 0, items.Count - 1, comparison);
    }

    private void QuickSortRange<T>(IList<T> items, int low, int high, Comparison<T> comparison)
    {
        while (low < high)
        {
            var pivotIndex = _random.Next(low, high + 1);
            var pivot = items[pivotIndex];

            // 3-way partition: [low..lt-1] < pivot, [lt..gt] == pivot, [gt+1..high] > pivot
            var lt = low;
            var i = low;
            var gt = high;

            while (i <= gt)
            {
                var cmp = comparison(items[i], pivot);
                if (cmp < 0)
                {
                    (items[lt], items[i]) = (items[i], items[lt]);
                    lt++;
                    i++;
                }
                else if (cmp > 0)
                {
                    (items[i], items[gt]) = (items[gt], items[i]);
                    gt--;
                }
                else
                {
                    i++;
                }
            }

            // Recurse on smaller partition, tail-call iterate on larger partition to bound stack depth O(log n)
            if (lt - low < high - gt)
            {
                QuickSortRange(items, low, lt - 1, comparison);
                low = gt + 1;
            }
            else
            {
                QuickSortRange(items, gt + 1, high, comparison);
                high = lt - 1;
            }
        }
    }
}
