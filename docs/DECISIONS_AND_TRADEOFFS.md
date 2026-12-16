# Decisions and Tradeoffs

## 1. Single `ApplicationUser` Entity for Customers and Admins
- **Context**: ASP.NET Core Identity provides `IdentityUser`. The spec requires Customer and Admin roles without duplicating a separate Customer entity.
- **Decision**: Extend `IdentityUser` as `ApplicationUser` with `FullName` and normalized `PhoneNumber`, using ASP.NET Core Identity Roles (`Customer`, `Admin`).
- **Reason**: Avoids dual-table sync issues and adheres to spec Section 19.
- **Consequences**: `Booking.CustomerId` and `Ticket.CustomerId` reference `ApplicationUser.Id` (`string`).
- **Date**: 2026-12-16

## 2. SQL Server Concurrency Strategy (`sp_getapplock` + Transaction)
- **Context**: Segment-based seat reservations require preventing two concurrent transactions from booking overlapping `[StartSequence, EndSequence)` intervals on the same `(TrainTripId, SeatId)`. RowVersion alone cannot prevent phantom overlapping inserts.
- **Decision**: Use a SQL Server database transaction with `IsolationLevel.ReadCommitted` combined with `sp_getapplock` keyed on `TrainTrip_{TrainTripId}` (acquired exclusively within the transaction), plus revalidating availability inside the transaction before inserting `SeatReservation` rows.
- **Alternatives Considered**: `Serializable` isolation (higher deadlock risk on range scans) or C# `SemaphoreSlim` (does not work across multiple web instances).
- **Reason**: `sp_getapplock` with `@LockOwner = 'Transaction'` serializes seat allocation per `TrainTripId` at the SQL Server level without locking unrelated trips or causing index-range deadlocks.
- **Date**: 2026-12-16

## 3. LocalDB (`(localdb)\MSSQLLocalDB`) for Development & Integration Tests
- **Context**: Concurrency and migration tests require real SQL Server behavior rather than EF Core InMemory.
- **Decision**: Configure `(localdb)\MSSQLLocalDB` as the default development and integration-test database server, with `appsettings.json` overridable for SQLEXPRESS or full SQL Server.
- **Date**: 2026-12-16
