namespace RailOpt.Analysis.Sorting;

public enum SortingAlgorithmType
{
    MergeSort = 1,
    RandomizedQuickSort = 2
}

public interface ISortAlgorithm
{
    string Name { get; }
    void Sort<T>(IList<T> items, Comparison<T> comparison);
}
