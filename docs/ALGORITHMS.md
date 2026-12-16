# RailOpt Academic Algorithms & Complexity Analysis

All algorithms in `RailOpt.Analysis` are implemented from scratch without `List.Sort()`, `Array.Sort()`, or LINQ `OrderBy()`.

## 1. Merge Sort (`MergeSortAlgorithm`)
- **Strategy**: Divide and Conquer. Splits array into two halves, recursively sorts each half, and merges in linear time using `<= 0` comparison to preserve stability.
- **Recurrence**: $T(n) = 2T(n/2) + \Theta(n)$
- **Master Theorem** ($a=2, b=2, f(n)=\Theta(n) \implies \log_b a = 1$): $T(n) = \Theta(n \log n)$ in best, average, and worst cases.
- **Auxiliary Space**: $O(n)$ for the merge buffer.

## 2. Randomized QuickSort (`RandomizedQuickSortAlgorithm`)
- **Strategy**: 3-way Dutch National Flag partitioning around a uniformly random pivot (`[low, high]`), with tail-call iteration on the larger partition.
- **Expected Time**: $O(n \log n)$. Randomization ensures no fixed input ordering (already sorted, reverse sorted) triggers worst-case behavior deterministically.
- **Worst-Case Time**: $O(n^2)$ (vanishingly unlikely; $O(n)$ on all-equal inputs due to 3-way partitioning).
- **Auxiliary Stack Space**: $O(\log n)$ guaranteed worst-case stack depth via smaller-partition-first recursion.

## 3. Randomized Quickselect (`QuickSelectAlgorithm`)
- **Indexing Convention**: 1-based `k` (`k = 1` returns the smallest element under the supplied `Comparison<T>`).
- **Strategy**: 3-way randomized partitioning, recursing/looping only into the partition containing index `k - 1`.
- **Expected Time**: $O(n)$; **Worst-Case Time**: $O(n^2)$.
- **Railway Use Cases**: K-th cheapest train, median ticket price, K-th earliest arrival, K-th most profitable booking.

## 4. 0/1 Knapsack Dynamic Programming (`KnapsackSolver`)
- **Model**: Maximize $\sum v_i x_i$ subject to $\sum w_i x_i \le W$, $x_i \in \{0, 1\}$, where $w_i$ = seats required, $v_i$ = expected revenue, $W$ = available segment capacity.
- **Recurrence**:
  - If $w_i > w$: `dp[i, w] = dp[i-1, w]`
  - Else: `dp[i, w] = max(dp[i-1, w], v_i + dp[i-1, w - w_i])`
- **Complexity**: Time $O(n \cdot W)$, Space $O(n \cdot W)$ (full table retained when reconstruction/visualization is requested).
