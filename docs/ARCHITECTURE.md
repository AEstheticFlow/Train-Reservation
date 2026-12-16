# RailOpt Architecture

## Overview

RailOpt uses a simple, modular, layered architecture built on ASP.NET Core MVC (.NET 10) and SQL Server with Entity Framework Core.

## Solution Structure

- `src/RailOpt.Domain`: Core entities, enums, and domain-level validation rules. Zero dependencies on EF Core, MVC, or UI.
- `src/RailOpt.Application`: Use-case coordination, application services, DTOs, and minimal interfaces for external dependencies. Depends only on `RailOpt.Domain`.
- `src/RailOpt.Infrastructure`: EF Core `DbContext`, entity configurations, migrations, seed data, and ASP.NET Core Identity persistence. Depends on `RailOpt.Application` and `RailOpt.Domain`.
- `src/RailOpt.Analysis`: Independent academic algorithm implementations (Merge Sort, Randomized QuickSort, Quickselect, 0/1 Knapsack DP), benchmarking, and synthetic dataset generation. No dependencies on booking workflows or EF Core.
- `src/RailOpt.Visualization`: Railway network, schedule, seat occupancy, and algorithm execution visualization/simulation. Must not modify live bookings.
- `src/RailOpt.Web`: ASP.NET Core MVC controllers, Razor views, ViewModels, Admin area, and authentication UI.
- `tests/`: xUnit test projects for Domain, Application, and Analysis.

## Dependency Direction

```text
Web
 ├── Application
 ├── Infrastructure
 ├── Analysis
 └── Visualization

Application
 └── Domain

Infrastructure
 ├── Application
 └── Domain

Analysis
 └── Independent

Visualization
 ├── Domain
 └── Application
```
