namespace RailOpt.Analysis.Sorting;

/// <summary>
/// Stable, bottom-up/top-down Merge Sort with O(n log n) time and O(n) auxiliary space.
/// </summary>
public sealed class MergeSortAlgorithm : ISortAlgorithm
{
    public string Name => "Merge Sort";

    public void Sort<T>(IList<T> items, Comparison<T> comparison)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(comparison);

        if (items.Count <= 1)
            return;

        var buffer = new T[items.Count];
        SortRange(items, buffer, 0, items.Count - 1, comparison);
    }

    private static void SortRange<T>(IList<T> items, T[] buffer, int left, int right, Comparison<T> comparison)
    {
        if (left >= right)
            return;

        var mid = left + (right - left) / 2;
        SortRange(items, buffer, left, mid, comparison);
        SortRange(items, buffer, mid + 1, right, comparison);
        Merge(items, buffer, left, mid, right, comparison);
    }

    private static void Merge<T>(IList<T> items, T[] buffer, int left, int mid, int right, Comparison<T> comparison)
    {
        var i = left;
        var j = mid + 1;
        var k = left;

        while (i <= mid && j <= right)
        {
            // <= 0 preserves stability for equal elements
            if (comparison(items[i], items[j]) <= 0)
            {
                buffer[k++] = items[i++];
            }
            else
            {
                buffer[k++] = items[j++];
            }
        }

        while (i <= mid)
        {
            buffer[k++] = items[i++];
        }

        while (j <= right)
        {
            buffer[k++] = items[j++];
        }

        for (var idx = left; idx <= right; idx++)
        {
            items[idx] = buffer[idx];
        }
    }
}
