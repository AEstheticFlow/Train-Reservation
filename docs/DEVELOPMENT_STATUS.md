# Development Status

## Completed
- **Phase 0 — Project Foundation**: Solution, layered projects, NuGet packages, `.gitignore`, baseline docs, template `Class1.cs` files cleaned up.
- **Phase 1 & 2 — Domain and Database**: All 13 domain entities (including `PaymentTransaction` and `NotificationLog`), enums, domain rules (`RouteRules`, `SeatNumberingRules`, `SegmentOverlapRules`, `ScheduleCalculator`, `PricingRules`, `PaymentValidationRules`), `ApplicationUser`, `RailOptDbContext`, EF Core configurations, `InitialCreate` + `AddEnhancements` migrations, additive/idempotent bidirectional `DbSeeder`, and Domain unit tests.
- **Phase 3 — Authentication & Customer Profiles**: Registration (with phone normalization), Customer & Admin login, Logout, Profile management, Password change, Password recovery, role-based authorization (`Admin`, `Customer`).
- **Phase 4 — Admin Railway Management**: Stations, Routes & ordered RouteStations, Trains/Carriages/Global Seats, Trips & Schedules, Customer & Booking oversight, Gate Ticket Scanner, Notification Audit Log.
- **Phase 5 & 6 — Search & Academic Algorithms**: `TripSearchService` (direct + 1-transfer multi-route journeys), `MergeSortAlgorithm`, `RandomizedQuickSortAlgorithm`, `QuickSelectAlgorithm`, `KnapsackSolver`, `SyntheticDatasetGenerator`, `SortingBenchmarkService`, and Analysis unit tests.
- **Phase 7 & 8 — Booking, Tickets, QR, Payments, Notifications & Cancellation**: `BookingService` with SQL Server `sp_getapplock` concurrency protection, first-K allocation & physical 2×2 carriage seat map, one ticket per seat with cryptographic `ValidationToken` & pure-C# ISO-18004 SVG QR code (`QrCodeSvgGenerator`), payment checkout & refund ledger, Email/SMS notification logging, partial ticket cancellation, seat count increase/decrease, atomic cancellation, transfer checkout with rollback, and SQL Server integration/concurrency tests.
- **Phase 9 & 10 — Analysis Dashboard & Visualization**: Modern Admin Operations dashboard, interactive Chart.js distribution/type benchmarks, client-side Merge/QuickSort step visualizer, Quickselect, 0/1 Knapsack DP table with highlighted optimal backtracking path, Cytoscape.js network graph synced with the train movement simulator, and 2×2 carriage seat occupancy view.
- **Phase 11 & 12 — UI Overhaul & Documentation**: Cohesive RailOpt modern design system across Customer and Admin portals, updated `docs/` suite.
- **High-Scale Data Pipeline (100k Trips)**: Added zero-dependency Python CSV generator (`scripts/generate_100k_trips.py`), chunked `SqlBulkCopy` importer (`TripCsvBulkImportService`, CLI `--import-csv`, and Admin `Trips` upload/import UI), composite `TripSchedules(StationId, DepartureDateTime)` index, optimized `TripSearchService` (eliminated seat fan-out), and paginated Admin Trips (`50/page`).

## In Progress
- None.

## Pending
- None (`docs/FUTURE_ENHANCEMENTS.md` items all implemented).

## Known Issues
- See `docs/KNOWN_ISSUES.md` (NU1902/NU1903 NuGet advisory warnings on `.NET 10.0.0` packages).

## Last Updated
- 2026-12-16
