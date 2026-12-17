# Features Changelog

## [Phase 0] - 2026-12-16
- Initialized `RailOpt.slnx` solution with 6 source projects and 3 xUnit test projects.

## [Phases 1-12] - 2026-12-16
- Implemented full Railway Domain, EF Core SQL Server schema (`InitialCreate`), and repeatable `DbSeeder`.
- Implemented ASP.NET Core Identity authentication, Customer registration/profile/password recovery, and Admin role protection.
- Implemented Admin CRUD for Stations, Routes, Trains, Carriages, Seats, Trips, and Customer/Booking oversight.
- Implemented Customer Trip Search with selectable Merge Sort and Randomized QuickSort.
- Implemented Segment-Based Seat Allocation (first-K), SQL Server `sp_getapplock` concurrency, one-ticket-per-seat generation, printable tickets, booking seat modification, and atomic cancellation.
- Implemented Quickselect, 0/1 Knapsack DP, Synthetic Dataset Generator, Sorting Benchmark Service, Chart.js Analysis Dashboard, and Cytoscape.js Visualization & Simulation.
- Verified with 21 passing xUnit tests (including real SQL Server concurrency tests).

## [Enhancements & UI Overhaul] - 2026-12-16
- **QR Code Boarding Passes & Gate Scanner**: Added `Ticket.ValidationToken`, pure-C# `QrCodeSvgGenerator`, boarding pass print layout, and Admin `VerifyTicket` gate scanner.
- **Payment Checkout & Refund Ledger**: Added `PaymentTransaction`, `PaymentValidationRules`, card/wallet/sandbox checkout UI, and automated charge/refund tracking.
- **Email & SMS Notifications**: Added `NotificationLog`, `INotificationService` / `NotificationService` (with optional SMTP support), passenger inbox tab, and Admin notification audit log.
- **Partial Ticket Cancellation**: Added `BookingService.CancelTicketAsync` allowing per-seat cancellation and partial refunds while preserving booking invariants.
- **Multi-Route 1-Transfer Planning**: Added `TripSearchService.SearchTransferJourneysAsync`, `BookingService.ConfirmTransferBookingAsync`, and bidirectional `ALX-CAI` / `ASY-CAI` seeded routes & trips.
- **UI/UX Overhaul**: Redesigned Customer and Admin interfaces with a unified RailOpt theme, 2×2 physical carriage seat grids, timeline itinerary cards, Knapsack DP backtracking path highlighting, and an interactive Merge/QuickSort step visualizer.

## [100k Python CSV & Bulk Ingestion] - 2026-12-17
- Added `scripts/generate_100k_trips.py` and `scripts/generate-and-import-100k.bat` to generate 100,000 random trips in <1s into `data/railopt_100k_trips.csv`.
- Implemented `ITripBulkImportService` / `TripCsvBulkImportService` using 10,000-row chunked `SqlBulkCopy` (table lock, 300s timeout, automatic `TripSchedules` generation, and batched cleanup).
- Added composite SQL Server index `IX_TripSchedules_StationId_DepartureDateTime`, optimized `TripSearchService` seat counting, and added 50/page pagination + CSV import controls in `Admin/Trips`.
