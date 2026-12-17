using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RailOpt.Domain.Enums;
using RailOpt.Infrastructure.Data;
using RailOpt.Infrastructure.Seeders;

namespace RailOpt.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = DbSeeder.AdminRole)]
public class DashboardController : Controller
{
    private readonly RailOptDbContext _db;

    public DashboardController(RailOptDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.StationCount = await _db.Stations.CountAsync();
        ViewBag.RouteCount = await _db.Routes.CountAsync();
        ViewBag.TrainCount = await _db.Trains.CountAsync();
        ViewBag.TripCount = await _db.TrainTrips.CountAsync();
        ViewBag.ConfirmedBookingCount = await _db.Bookings.CountAsync(b => b.Status == BookingStatus.Confirmed);
        ViewBag.ActiveTicketCount = await _db.Tickets.CountAsync(t => t.Status == TicketStatus.Active);
        ViewBag.NotificationCount = await _db.NotificationLogs.CountAsync();

        var totalCharges = await _db.PaymentTransactions
            .Where(p => p.TransactionType == PaymentTransactionType.Charge || p.TransactionType == PaymentTransactionType.AdditionalCharge)
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

        var totalRefunds = await _db.PaymentTransactions
            .Where(p => p.TransactionType == PaymentTransactionType.PartialRefund || p.TransactionType == PaymentTransactionType.FullRefund)
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

        ViewBag.TotalRevenue = await _db.Bookings
            .Where(b => b.Status == BookingStatus.Confirmed)
            .SumAsync(b => (decimal?)b.TotalPrice) ?? 0m;
        ViewBag.GrossCharges = totalCharges;
        ViewBag.TotalRefunds = totalRefunds;

        ViewBag.RecentBookings = await _db.Bookings
            .Include(b => b.TrainTrip).ThenInclude(t => t.Train)
            .Include(b => b.SourceStation)
            .Include(b => b.DestinationStation)
            .OrderByDescending(b => b.CreatedAt)
            .Take(6)
            .ToListAsync();

        return View();
    }
}
