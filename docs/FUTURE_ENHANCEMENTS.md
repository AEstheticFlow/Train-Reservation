# Future Enhancements

## 1. QR Code Ticket Validation
- **Description**: Generate a signed QR code on each individual ticket for gate scanning.
- **Problem Solved**: Enables fast digital boarding verification.
- **Expected User Benefit**: Paperless, tamper-evident ticket checks.
- **Related Modules**: `RailOpt.Web`, `RailOpt.Application`
- **Required Database Changes**: Optional `ValidationToken` column on `Ticket`.
- **Dependencies**: QR generation library (e.g., QRCoder).
- **Suggested Approach**: Render inline SVG QR code on `Ticket/Details` and `Ticket/Print`.
- **Priority**: Medium
- **Status**: Proposed
- **Risks/Limitations**: Requires scanner endpoint and offline key rotation if used in production.

## 2. Email & SMS Notifications
- **Description**: Send booking confirmations, modification alerts, and cancellation receipts via Email/SMS.
- **Problem Solved**: Keeps customers informed without logging into the dashboard.
- **Related Modules**: `RailOpt.Application`, `RailOpt.Infrastructure`
- **Priority**: High
- **Status**: Proposed
- **Risks/Limitations**: Requires external SMTP/SMS provider credentials.

## 3. Online Payment Gateway Integration
- **Description**: Integrate Stripe or similar payment provider for ticket checkout and refunds.
- **Related Modules**: `RailOpt.Application`, `RailOpt.Web`
- **Required Database Changes**: `PaymentTransaction` entity.
- **Priority**: High
- **Status**: Proposed

## 4. Partial Ticket Cancellation
- **Description**: Allow customers to cancel specific individual tickets rather than only decreasing seat count or cancelling the entire booking.
- **Related Modules**: `RailOpt.Application`, `RailOpt.Web`
- **Priority**: Medium
- **Status**: Proposed

## 5. Multi-Route / Transfer Journey Planning
- **Description**: Support connecting trips across multiple routes with layover validation.
- **Related Modules**: `RailOpt.Application`, `RailOpt.Domain`
- **Priority**: Medium
- **Status**: Proposed
