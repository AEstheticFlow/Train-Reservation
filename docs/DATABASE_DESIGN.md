# RailOpt Database Design

## Database Engine
- **SQL Server** (`(localdb)\MSSQLLocalDB` for local development/testing; configurable via `ConnectionStrings:DefaultConnection`).
- **EF Core 10 Code First** with migrations in `src/RailOpt.Infrastructure/Migrations`.

## Core Entities & Relationships

1. **ApplicationUser** (`AspNetUsers`)
   - Extends `IdentityUser` with `FullName` (`nvarchar(150)`) and `CreatedAt`.
   - Unique index on `Email`; index on `PhoneNumber`.
   - Roles: `Admin`, `Customer` (via ASP.NET Core Identity).
2. **Station** (`Stations`)
   - `Id`, `Name` (unique), `Code` (unique), `City`, `IsActive`.
3. **Route** (`Routes`) & **RouteStation** (`RouteStations`)
   - `Route`: `Id`, `Name`, `Code` (unique), `Description`, `IsActive`.
   - `RouteStation`: `Id`, `RouteId`, `StationId`, `Sequence`, `DistanceFromPreviousKm` (`decimal(10,2)`), `StopDurationMinutes`.
   - Unique indexes on `(RouteId, Sequence)` and `(RouteId, StationId)`.
4. **Train** (`Trains`), **TrainCarriage** (`TrainCarriages`), & **Seat** (`Seats`)
   - `Train`: `Id`, `TrainNumber` (unique), `Name`, `Description`, `IsActive`.
   - `TrainCarriage`: `Id`, `TrainId`, `CarriageNumber`, `Capacity` (default 60 via `RailOpt:DefaultCarriageCapacity`). Unique index on `(TrainId, CarriageNumber)`.
   - `Seat`: `Id`, `CarriageId`, `SeatNumber` (globally sequential across the train), `RowNumber`, `ColumnNumber`, `SeatType`, `IsActive`. Unique indexes on `(CarriageId, RowNumber, ColumnNumber)` and `(CarriageId, SeatNumber)`.
5. **TrainTrip** (`TrainTrips`) & **TripSchedule** (`TripSchedules`)
   - `TrainTrip`: `Id`, `TrainId`, `RouteId`, `DepartureDateTime`, `BaseSpeedKmh` (`decimal(8,2)`), `Status`, `CreatedAt`.
   - `TripSchedule`: `Id`, `TrainTripId`, `StationId`, `Sequence`, `ArrivalDateTime`, `DepartureDateTime` (nullable at final station), `StopDurationMinutes`, `CumulativeDistanceKm`. Unique index on `(TrainTripId, Sequence)`.
6. **Booking** (`Bookings`), **SeatReservation** (`SeatReservations`), & **Ticket** (`Tickets`)
   - `Booking`: `Id`, `BookingReference` (unique), `CustomerId` (FK to `ApplicationUser`), customer snapshots (`CustomerNameSnapshot`, `CustomerEmailSnapshot`, `CustomerPhoneSnapshot`), `TrainTripId`, `SourceStationId`, `DestinationStationId`, `SourceSequence`, `DestinationSequence`, `NumberOfSeats`, `TotalPrice` (`decimal(18,2)`), `Status`, `CreatedAt`, `UpdatedAt`, `CancelledAt`.
   - `SeatReservation`: `Id`, `BookingId`, `TrainTripId`, `SeatId`, `StartSequence`, `EndSequence`, `Status` (`Active`/`Released`). Index on `(TrainTripId, SeatId, Status)`.
   - `Ticket`: `Id`, `TicketNumber` (unique), `ValidationToken` (unique, `nvarchar(64)`), `BookingId`, `CustomerId`, `TrainTripId`, `SeatReservationId` (unique 1:1 with `SeatReservation`), `SeatId`, `SourceStationId`, `DestinationStationId`, `Price` (`decimal(18,2)`), `Status`, `IssuedAt`, `CancelledAt`.
7. **PaymentTransaction** (`PaymentTransactions`) & **NotificationLog** (`NotificationLogs`)
   - `PaymentTransaction`: `Id`, `TransactionReference` (unique), `BookingId`, `CustomerId`, `Amount` (`decimal(18,2)`), `Currency`, `PaymentMethod`, `CardLast4`, `Status`, `TransactionType` (`Charge`/`AdditionalCharge`/`PartialRefund`/`FullRefund`), `ProviderReference`, `Notes`, `CreatedAt`.
   - `NotificationLog`: `Id`, `BookingId` (nullable), `CustomerId`, `Recipient`, `Channel` (`Email`/`Sms`), `EventType`, `Subject`, `Message`, `Status`, `CreatedAt`.

## Delete & Historical Preservation Policy
- All `Booking`, `SeatReservation`, and `Ticket` foreign keys use `DeleteBehavior.Restrict` to preserve historical records and avoid SQL Server multiple-cascade-path conflicts.
- Cancellations and seat-count reductions update `Status` and `CancelledAt` rather than deleting rows.
