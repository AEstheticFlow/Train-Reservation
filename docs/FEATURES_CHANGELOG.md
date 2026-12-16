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
