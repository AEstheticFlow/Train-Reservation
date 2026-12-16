# Authentication and Security

## Roles
- `Customer`: Registered passengers who can search trips, book seats, view/print their own tickets, modify/cancel their own bookings, and manage their profile.
- `Admin`: Privileged role with access to the `Admin` area (Stations, Routes, Trains, Carriages, Seats, Trips, Customers, Bookings, Analysis Dashboard, Visualization).

## Password & Account Security
- Managed via **ASP.NET Core Identity** (`ApplicationUser : IdentityUser`).
- Passwords hashed with PBKDF2 (Identity default). Plaintext passwords are never stored or logged.
- Password policy: minimum 8 characters, uppercase, lowercase, digit, and non-alphanumeric required.
- Lockout enabled after 5 failed attempts.
- Phone numbers normalized to `+?[0-9]{7,15}` before storage.

## Authorization & Ownership Checks
- Admin endpoints use `[Area("Admin")]` and `[Authorize(Roles = "Admin")]`.
- Customer booking/ticket operations use `[Authorize]` and derive `CustomerId` exclusively from `User.FindFirstValue(ClaimTypes.NameIdentifier)` on the server, never trusting client-submitted IDs.
- All state-changing MVC POST actions use `[ValidateAntiForgeryToken]`.
