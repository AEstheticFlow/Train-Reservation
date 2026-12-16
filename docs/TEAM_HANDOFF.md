# Team Handoff Guide

1. **Install Prerequisites**: Install .NET 10 SDK (`10.0.401`+) and SQL Server Express (`.\SQLEXPRESS`) or SQL Server Developer Edition.
2. **Configure Database**: Verify `ConnectionStrings:DefaultConnection` in `src/RailOpt.Web/appsettings.json` (defaults to `Server=.\SQLEXPRESS;Database=RailOptDb;...`).
3. **Configure Development Admin & Customer Seed Credentials** (never commit secrets):
   ```powershell
   cd src/RailOpt.Web
   dotnet user-secrets init
   dotnet user-secrets set "Seed:AdminEmail" "admin@railopt.local"
   dotnet user-secrets set "Seed:AdminPassword" "<StrongAdminPassword!1>"
   dotnet user-secrets set "Seed:CustomerEmail" "customer@railopt.local"
   dotnet user-secrets set "Seed:CustomerPassword" "<StrongCustomerPassword!1>"
   ```
4. **Run Migrations**:
   ```powershell
   dotnet ef database update --project src/RailOpt.Infrastructure --startup-project src/RailOpt.Web
   ```
5. **Seed Data**: Automatically runs on startup in Development via `DbSeeder.SeedAsync` (idempotent).
6. **Run the Application**:
   ```powershell
   dotnet run --project src/RailOpt.Web
   ```
7. **Run Tests** (requires `.\SQLEXPRESS` running):
   ```powershell
   dotnet test
   ```
8. **Create a Feature Branch**: Branch from `develop` using `feature/<module-name>` (e.g., `feature/qr-tickets`).
9. **Module Interaction**: `Web` -> `Application` / `Infrastructure` / `Analysis` / `Visualization`; `Application` -> `Domain`; `Analysis` is independent.
10. **Business Rules**: See [BUSINESS_RULES.md](BUSINESS_RULES.md).
11. **Implementing a New Feature**: Document changes in `docs/` first, implement in the appropriate layer, add xUnit tests, run `dotnet test`, and update `DEVELOPMENT_STATUS.md` and `FEATURES_CHANGELOG.md`.
12. **Pending Future Enhancements**: See [FUTURE_ENHANCEMENTS.md](FUTURE_ENHANCEMENTS.md) (QR codes, Email/SMS notifications, Payment Gateway, Partial Ticket Cancellation, Multi-route planning).
