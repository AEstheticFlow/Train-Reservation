# RailOpt Business Rules

## 1. Stations & Routes
- Station names and codes must be unique.
- A Route is an ordered sequence of `RouteStation` entries (`Sequence` 1, 2, ..., N).
- A route must contain at least 2 distinct stations (a station cannot appear more than once in the same route).
- The first station (`Sequence == 1`) has `DistanceFromPreviousKm == 0`.
- Every subsequent station (`Sequence > 1`) has `DistanceFromPreviousKm > 0` and `StopDurationMinutes >= 0`.
- Total route distance is the sum of `DistanceFromPreviousKm` across all `RouteStation` entries.

## 2. Trains, Carriages & Seats
- A Train has 1 or more `TrainCarriage` records, each with a configurable `Capacity` (default: 60, configured via settings/parameter, never hardcoded as a magic number).
- Seats have global sequential `SeatNumber` across the entire train (e.g., Carriage 1: 1..60, Carriage 2: 61..120).
- Every `Seat` stores its physical `CarriageId`, `RowNumber`, `ColumnNumber`, and `SeatNumber`. Consecutive `SeatNumber` values do not imply physical adjacency.

## 3. Trips & Schedules
- A `TrainTrip` schedules a `Train` on a `Route` at a `DepartureDateTime` with `BaseSpeedKmh > 0`.
- Travel time for segment `i` = `(DistanceFromPreviousKm / BaseSpeedKmh) * 60` minutes.
- At intermediate stations, `DepartureDateTime = ArrivalDateTime + StopDurationMinutes`.
- If a `TrainTrip` has active/confirmed bookings, its `RouteId`, `TrainId`, `DepartureDateTime`, or `BaseSpeedKmh` cannot be silently modified.

## 4. Search & Sorting
- Valid trips for `(sourceStationId, destinationStationId, travelDate, seatCount)` must:
  1. Contain both stations on the route.
  2. Have `sourceSequence < destinationSequence` (correct direction only).
  3. Depart from the source station on `travelDate`.
  4. Have at least `seatCount` available seats for `[sourceSequence, destinationSequence)`.
- Sorting is performed by user-selected algorithm (**Merge Sort** or **Randomized QuickSort**) and criterion (**Earliest Departure**, **Earliest Arrival**, **Shortest Duration**, **Lowest Price**, **Most Available Seats**), with deterministic tie-breaking (`criterion -> DepartureTime -> TrainNumber`).

## 5. Segment-Based Seat Allocation
- Reservations are interval-based: `[StartSequence, EndSequence)`.
- Two intervals `[s1, e1)` and `[s2, e2)` overlap iff `s1 < e2 && s2 < e1`.
- Customers choose only `NumberOfSeats` (K). The system selects the first K available seats ordered by global `SeatNumber` ascending.
- Proposed allocations are not locked until confirmation; availability is revalidated inside a SQL Server transaction at confirmation time.

## 6. Bookings, Tickets & Modifications
- **One ticket per seat**: A booking for K seats creates 1 `Booking`, K `SeatReservation` records, and K `Ticket` records.
- Ticket Price = `JourneyDistanceKm * PricePerKm` (configurable). Booking `TotalPrice` = sum of active ticket prices.
- **Invariant**: For every active booking:
  `Booking.NumberOfSeats == Active Tickets Count == Active SeatReservations Count`.
- **Increasing seats**: Revalidates availability in a transaction, allocates first additional `delta` seats, creates new reservations and tickets, updates `NumberOfSeats` and `TotalPrice`.
- **Decreasing seats**: Cancels excess tickets (retaining earliest issued tickets deterministically), releases their reservations, updates `NumberOfSeats` and `TotalPrice`, and preserves historical records.
- **Cancellation**: Allowed before departure from the booked source station. Atomically marks booking `Cancelled`, cancels all active tickets, and releases all active seat reservations without deleting historical rows.
