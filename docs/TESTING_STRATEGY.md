# Testing Strategy

## Test Projects (xUnit)
1. **`tests/RailOpt.Domain.Tests`**: Pure domain rule tests (`RouteRules`, `SeatNumberingRules`, `SegmentOverlapRules`, `ScheduleCalculator`, `PricingRules`).
2. **`tests/RailOpt.Analysis.Tests`**: Algorithm correctness and edge-case tests (`MergeSortAlgorithm` stability/duplicates, `RandomizedQuickSortAlgorithm`, `QuickSelectAlgorithm` duplicates/bounds/median, `KnapsackSolver` DP & reconstruction, `SortingBenchmarkService`).
3. **`tests/RailOpt.Application.Tests`**: End-to-end SQL Server (`.\SQLEXPRESS`, `RailOptTestDb`) integration and concurrency tests:
   - Forward vs. reverse direction search & non-overlapping segment seat reuse.
   - Booking confirmation (1 ticket per seat), seat increase/decrease invariants, and cancellation seat release.
   - Parallel concurrent booking attempts verified under `sp_getapplock`.

## Running Tests
```powershell
dotnet test
```
