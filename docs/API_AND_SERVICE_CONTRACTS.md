# API and Service Contracts

## Application Services (`RailOpt.Application`)
- **`RailwayAdminService`**: Station CRUD, Route/RouteStation ordered CRUD (blocks edits when confirmed bookings exist), Train/Carriage/Global Seat generation, Trip creation & schedule recalculation.
- **`TripSearchService`**:
  - `SearchTripsAsync(sourceStationId, destinationStationId, travelDate, seatCount)` — validates route direction (`sourceSequence < destinationSequence`), calculates segment availability, journey distance, and ticket price.
  - `SearchTransferJourneysAsync(sourceStationId, destinationStationId, travelDate, seatCount)` — discovers valid 1-transfer connecting itineraries within `[MinTransferLayoverMinutes, MaxTransferLayoverMinutes]`.
- **`BookingService`**:
  - `GetProposedAllocationAsync(...)` & `GetProposedTransferAllocationAsync(...)` — return first-K available seats ordered by `SeatNumber` ascending plus full physical carriage layout.
  - `ConfirmBookingAsync(..., PaymentRequestDto? payment)` & `ConfirmTransferBookingAsync(...)` — SQL Server transaction + `sp_getapplock`, validates payment, revalidates availability, creates `Booking`, `SeatReservation`s, 1 `Ticket` with `ValidationToken` per seat, `PaymentTransaction`, and dispatches `INotificationService`.
  - `ModifyBookingSeatsAsync(...)` — increases or decreases seats atomically while maintaining `NumberOfSeats == Active Tickets == Active SeatReservations` and logging `AdditionalCharge`/`PartialRefund`.
  - `CancelTicketAsync(...)` — partial ticket cancellation for an individual seat with partial refund and reservation release.
  - `CancelBookingAsync(...)` — atomically cancels booking & tickets, releases reservations, and records `FullRefund`.
  - `VerifyTicketAsync(rawCode)` — verifies ticket `ValidationToken`, `TicketNumber`, or `RAILOPT|TicketNumber|ValidationToken` QR payload for gate boarding.
- **`QrCodeSvgGenerator`**: Pure-C# ISO/IEC 18004 Byte-mode (ECC Level M) SVG QR renderer.
- **`INotificationService` / `NotificationService`**: Persists Email & SMS audit records (`NotificationLogs`) with optional SMTP delivery.

## Analysis Services (`RailOpt.Analysis`)
- `MergeSortAlgorithm` & `RandomizedQuickSortAlgorithm` (`ISortAlgorithm`)
- `QuickSelectAlgorithm` (`SelectKth`, `FindMedian`)
- `KnapsackSolver` (`Solve`)
- `SortingBenchmarkService` (`RunSortingBenchmarks`)

## Visualization Services (`RailOpt.Visualization`)
- `RailwayVisualizationService`: `GetNetworkGraphAsync`, `GetTripSimulationAsync`, `GetSeatOccupancyAsync` (strictly read-only).
