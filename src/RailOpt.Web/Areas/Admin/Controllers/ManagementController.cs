using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RailOpt.Application.Services;
using RailOpt.Infrastructure.Data;
using RailOpt.Infrastructure.Identity;
using RailOpt.Infrastructure.Seeders;

namespace RailOpt.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = DbSeeder.AdminRole)]
public class ManagementController : Controller
{
    private readonly RailOptDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly BookingService _bookingService;

    public ManagementController(
        RailOptDbContext db,
        UserManager<ApplicationUser> userManager,
        BookingService bookingService)
    {
        _db = db;
        _userManager = userManager;
        _bookingService = bookingService;
    }

    public async Task<IActionResult> Customers(string? search)
    {
        var query = _userManager.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => u.FullName.Contains(term) || (u.Email != null && u.Email.Contains(term)) || (u.PhoneNumber != null && u.PhoneNumber.Contains(term)));
        }

        var users = await query.OrderBy(u => u.FullName).ToListAsync();
        ViewBag.Search = search;
        return View(users);
    }

    public async Task<IActionResult> CustomerDetails(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        var bookings = await _db.Bookings
            .Include(b => b.TrainTrip).ThenInclude(t => t.Train)
            .Include(b => b.SourceStation)
            .Include(b => b.DestinationStation)
            .Include(b => b.Tickets)
            .Where(b => b.CustomerId == id)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync();

        ViewBag.Customer = user;
        return View(bookings);
    }

    public async Task<IActionResult> Bookings(string? search)
    {
        var query = _db.Bookings
            .Include(b => b.TrainTrip).ThenInclude(t => t.Train)
            .Include(b => b.SourceStation)
            .Include(b => b.DestinationStation)
            .Include(b => b.Tickets)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(b => b.BookingReference.Contains(term) || b.CustomerNameSnapshot.Contains(term) || b.CustomerEmailSnapshot.Contains(term));
        }

        var bookings = await query.OrderByDescending(b => b.CreatedAt).ToListAsync();
        ViewBag.Search = search;
        return View(bookings);
    }

    public async Task<IActionResult> BookingDetails(int id)
    {
        var booking = await _db.Bookings
            .Include(b => b.TrainTrip).ThenInclude(t => t.Train)
            .Include(b => b.SourceStation)
            .Include(b => b.DestinationStation)
            .Include(b => b.Tickets).ThenInclude(t => t.Seat).ThenInclude(s => s.Carriage)
            .Include(b => b.PaymentTransactions)
            .FirstOrDefaultAsync(b => b.Id == id);

        return booking is null ? NotFound() : View(booking);
    }

    [HttpGet]
    public async Task<IActionResult> VerifyTicket(string? code)
    {
        ViewBag.Code = code;
        ViewBag.Verification = string.IsNullOrWhiteSpace(code)
            ? null
            : await _bookingService.VerifyTicketAsync(code);
        ViewBag.SampleTickets = await _db.Tickets
            .OrderByDescending(t => t.IssuedAt)
            .Take(5)
            .Select(t => new { t.TicketNumber, t.ValidationToken, t.Status })
            .ToListAsync();

        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Notifications(string? search)
    {
        var query = _db.NotificationLogs
            .Include(n => n.Booking)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(n => n.Recipient.Contains(term) || n.Subject.Contains(term) || n.Message.Contains(term));
        }

        var logs = await query
            .OrderByDescending(n => n.CreatedAt)
            .Take(100)
            .ToListAsync();

        ViewBag.Search = search;
        return View(logs);
    }
}
