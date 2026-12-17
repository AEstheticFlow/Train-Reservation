# Future Enhancements

All planned enhancements below have been implemented in the current release:

## 1. QR Code Ticket Validation
- **Description**: Generate a cryptographically tokenized QR code on each individual ticket for gate scanning.
- **Related Modules**: `RailOpt.Web`, `RailOpt.Application`, `RailOpt.Domain`
- **Database Changes**: `Ticket.ValidationToken` (`nvarchar(64)`, unique index) added in `AddEnhancements` migration.
- **Implementation**: Pure-C# ISO-18004 SVG QR generator (`QrCodeSvgGenerator`) rendered inline on `Booking/Ticket` boarding passes, paired with the Admin Gate Scanner (`Admin/Management/VerifyTicket`) via `BookingService.VerifyTicketAsync`.
- **Status**: **Implemented**

## 2. Email & SMS Notifications
- **Description**: Send and log booking confirmations, modification alerts, partial/full ticket cancellations, and refund receipts via Email and SMS.
- **Related Modules**: `RailOpt.Application`, `RailOpt.Infrastructure`, `RailOpt.Web`
- **Database Changes**: `NotificationLogs` table (`NotificationLog` entity).
- **Implementation**: `INotificationService` / `NotificationService` dispatches via optional SMTP (`Smtp:*` config) and persists an auditable Email & SMS log visible in the passenger's `Booking/Dashboard` inbox and Admin `Admin/Management/Notifications`.
- **Status**: **Implemented**

## 3. Payment Gateway Checkout & Refund Ledger
- **Description**: Support Credit/Debit Card (Luhn + expiry + CVV validation via `PaymentValidationRules`), Mobile Wallet, and Instant Sandbox Checkout with automated charges and refunds.
- **Related Modules**: `RailOpt.Domain`, `RailOpt.Application`, `RailOpt.Web`
- **Database Changes**: `PaymentTransactions` table (`PaymentTransaction` entity).
- **Implementation**: Integrated into `Booking/SelectSeats`, `Booking/SelectTransfer`, `BookingService.ConfirmBookingAsync`, `ModifyBookingSeatsAsync`, `CancelTicketAsync`, and `CancelBookingAsync`, with full transaction ledgers on `Booking/Details` and `Admin/Management/BookingDetails`.
- **Status**: **Implemented**

## 4. Partial Ticket Cancellation
- **Description**: Allow customers to cancel specific individual tickets/seats inside a multi-seat booking without cancelling the entire booking.
- **Related Modules**: `RailOpt.Application`, `RailOpt.Web`
- **Implementation**: `BookingService.CancelTicketAsync` atomically cancels the selected ticket, releases its `SeatReservation`, recalculates `NumberOfSeats` and `TotalPrice` (auto-cancelling the booking if 0 active seats remain), issues a `PartialRefund` (or `FullRefund`), and sends a notification.
- **Status**: **Implemented**

## 5. Multi-Route / Transfer Journey Planning
- **Description**: Support connecting 1-transfer itineraries across intersecting routes with configurable layover bounds (`MinTransferLayoverMinutes` .. `MaxTransferLayoverMinutes`).
- **Related Modules**: `RailOpt.Application`, `RailOpt.Web`, `RailOpt.Infrastructure`
- **Implementation**: `TripSearchService.SearchTransferJourneysAsync`, `BookingService.GetProposedTransferAllocationAsync`, `BookingService.ConfirmTransferBookingAsync` (with compensating rollback if Leg 2 fails), bidirectional seeded corridors (`CAI-ALX`, `ALX-CAI`, `CAI-ASY`, `ASY-CAI`), and `Booking/SelectTransfer`.
- **Status**: **Implemented**
