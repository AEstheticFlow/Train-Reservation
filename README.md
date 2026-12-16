# RailOpt — Railway Booking and Algorithm Analysis System

RailOpt is a Railway Booking and Algorithm Design & Analysis platform built from scratch with **C#**, **ASP.NET Core MVC (.NET 10)**, **Entity Framework Core**, **SQL Server**, and **ASP.NET Core Identity**.

## Objectives

1. **Functional Railway Management & Customer Booking System**: Station/route/train/trip management, segment-based seat availability, automatic first-K seat allocation, one-ticket-per-seat generation, booking modification, and cancellation.
2. **Academic Algorithm Design & Analysis Platform**: Independent implementations and benchmarking of Merge Sort, Randomized QuickSort, Randomized Quickselect, and 0/1 Knapsack Dynamic Programming on railway datasets.

## Technology Stack

- **Backend**: C#, ASP.NET Core MVC (.NET 10)
- **Database**: SQL Server, Entity Framework Core 10
- **Authentication**: ASP.NET Core Identity
- **Frontend**: Razor Views, HTML, CSS, JavaScript, Bootstrap, Chart.js
- **Testing**: xUnit

## Project Structure

```text
RailOpt.slnx
├── src/
│   ├── RailOpt.Domain/          # Core entities, enums, domain rules
│   ├── RailOpt.Application/     # Services, DTOs, interfaces
│   ├── RailOpt.Infrastructure/  # EF Core DbContext, Identity, migrations, seeders
│   ├── RailOpt.Analysis/        # Sorting, selection, knapsack, benchmarking
│   ├── RailOpt.Visualization/   # Simulation and visualization services
│   └── RailOpt.Web/             # MVC Controllers, Views, ViewModels, Admin Area
├── tests/
│   ├── RailOpt.Domain.Tests/
│   ├── RailOpt.Application.Tests/
│   └── RailOpt.Analysis.Tests/
└── docs/
    ├── ARCHITECTURE.md
    ├── DEVELOPMENT_ROADMAP.md
    └── DEVELOPMENT_STATUS.md
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (verified with `10.0.401`)
- SQL Server (LocalDB, Express, or Developer Edition)

## Getting Started

```powershell
# Restore and build the entire solution
dotnet build

# Run all tests
dotnet test

# Run the web application
dotnet run --project src/RailOpt.Web
```

## Current Status

See [docs/DEVELOPMENT_STATUS.md](docs/DEVELOPMENT_STATUS.md) for current progress.
