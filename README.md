# RailOpt — Railway Booking and Algorithm Analysis System

RailOpt is a complete Railway Booking and Algorithm Design & Analysis platform built from scratch with **C#**, **ASP.NET Core MVC (.NET 10)**, **Entity Framework Core**, **SQL Server**, and **ASP.NET Core Identity**.

## Key Features

- **Customer Booking System**: Registration, login, profile management, direction-validated trip search, selectable academic sorting (**Merge Sort** / **Randomized QuickSort**), segment-based first-K seat allocation with physical carriage/seat layout, one-ticket-per-seat generation, printable tickets, booking seat modification (increase/decrease), and atomic cancellation.
- **Admin Operations Panel**: Role-protected management of Stations, ordered Routes, Trains/Carriages with global sequential seat numbering, Trips with calculated schedules, Customer directory, and Booking oversight.
- **Academic Algorithm & Analysis Platform**: From-scratch implementations of Merge Sort, Randomized QuickSort, Randomized Quickselect, 0/1 Knapsack Dynamic Programming, synthetic railway dataset generation (`100` to `100,000`), and `Stopwatch` benchmarking visualized with Chart.js.
- **Visualization & Simulation**: Read-only Cytoscape.js railway network graph, schedule viewer, in-memory train movement simulator, and segment seat occupancy viewer.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (verified with `10.0.401`)
- SQL Server Express (`.\SQLEXPRESS`) or SQL Server Developer Edition

## Setup & Running

1. **Configure Development Seed Credentials** (recommended via User Secrets, never commit plaintext passwords):
   ```powershell
   cd src/RailOpt.Web
   dotnet user-secrets init
   dotnet user-secrets set "Seed:AdminEmail" "admin@railopt.local"
   dotnet user-secrets set "Seed:AdminPassword" "<YourStrongAdminPassword!1>"
   dotnet user-secrets set "Seed:CustomerEmail" "customer@railopt.local"
   dotnet user-secrets set "Seed:CustomerPassword" "<YourStrongCustomerPassword!1>"
   ```

2. **Apply EF Core Migrations**:
   ```powershell
   dotnet ef database update --project src/RailOpt.Infrastructure --startup-project src/RailOpt.Web
   ```

3. **Run the Application**:
   ```powershell
   dotnet run --project src/RailOpt.Web
   ```
   Development seed data (stations, routes, trains, trips, and configured users) is applied automatically on startup.

4. **Run All Tests** (includes real SQL Server integration and concurrency tests on `.\SQLEXPRESS`):
   ```powershell
   dotnet test
   ```

## Documentation

- [Architecture](docs/ARCHITECTURE.md)
- [Database Design](docs/DATABASE_DESIGN.md)
- [Business Rules](docs/BUSINESS_RULES.md)
- [Algorithms & Complexity](docs/ALGORITHMS.md)
- [Authentication & Security](docs/AUTHENTICATION_AND_SECURITY.md)
- [API & Service Contracts](docs/API_AND_SERVICE_CONTRACTS.md)
- [Testing Strategy](docs/TESTING_STRATEGY.md)
- [Development Status](docs/DEVELOPMENT_STATUS.md)
- [Decisions & Tradeoffs](docs/DECISIONS_AND_TRADEOFFS.md)
- [Team Handoff Guide](docs/TEAM_HANDOFF.md)
- [Future Enhancements](docs/FUTURE_ENHANCEMENTS.md)
