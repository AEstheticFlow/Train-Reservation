# API and Service Contracts

## Application Services (`RailOpt.Application`)
- **`RailwayAdminService`**: Station CRUD, Route/RouteStation ordered CRUD (blocks edits when confirmed bookings exist), Train/Carriage/Global Seat generation, Trip creation & schedule recalculation.
- **`TripSearchService`**: `SearchTripsAsync(sourceStationId, destinationStationId, travelDate, seatCount)` — validates route direction (`sourceSequence < destinationSequence`), calculates segment availability, journey distance, and ticket price.
- **`BookingService`**:
  - `GetProposedAllocationAsync(...)` — returns first-K available seats ordered by `SeatNumber` ascending plus full physical carriage layout.
  - `ConfirmBookingAsync(...)` — SQL Server transaction + `sp_getapplock`, revalidates availability, creates `Booking`, `SeatReservation`s, and 1 `Ticket` per seat.
  - `ModifyBookingSeatsAsync(...)` — increases or decreases seats atomically while maintaining `NumberOfSeats == Active Tickets == Active SeatReservations`.
  - `CancelBookingAsync(...)` — atomically cancels booking & tickets and releases reservations without deleting historical rows.

## Analysis Services (`RailOpt.Analysis`)
- `MergeSortAlgorithm` & `RandomizedQuickSortAlgorithm` (`ISortAlgorithm`)
- `QuickSelectAlgorithm` (`SelectKth`, `FindMedian`)
- `KnapsackSolver` (`Solve`)
- `SortingBenchmarkService` (`RunSortingBenchmarks`)

## Visualization Services (`RailOpt.Visualization`)
- `RailwayVisualizationService`: `GetNetworkGraphAsync`, `GetTripSimulationAsync`, `GetSeatOccupancyAsync` (strictly read-only).
