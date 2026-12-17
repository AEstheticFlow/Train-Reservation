using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RailOpt.Application.DTOs;
using RailOpt.Application.Services;
using RailOpt.Application.Utilities;
using RailOpt.Domain.Enums;
using RailOpt.Domain.Rules;
using RailOpt.Infrastructure.Data;
using RailOpt.Infrastructure.Identity;
using RailOpt.Web.ViewModels;

namespace RailOpt.Web.Controllers;

[Authorize]
public class BookingController : Controller
{
    private readonly RailOptDbContext _db;
    private readonly BookingService _bookingService;
    private readonly UserManager<ApplicationUser> _userManager;

    public BookingController(RailOptDbContext db, BookingService bookingService, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _bookingService = bookingService;
        _userManager = userManager;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new UnauthorizedAccessException("User identity missing.");

    [HttpGet]
    public async Task<IActionResult> SelectSeats(int tripId, int sourceStationId, int destinationStationId, int seatCount)
    {
        try
        {
            var proposal = await _bookingService.GetProposedAllocationAsync(tripId, sourceStationId, destinationStationId, seatCount);
            return View(proposal);
        }
        catch (DomainException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction("Index", "Home");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(
        int tripId,
        int sourceStationId,
        int destinationStationId,
        int seatCount,
        CheckoutPaymentInputModel paymentInput)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        try
        {
            var payment = new PaymentRequestDto(
                paymentInput.PaymentMethod,
                string.IsNullOrWhiteSpace(paymentInput.CardHolderName) ? user.FullName : paymentInput.CardHolderName,
                paymentInput.CardNumber,
                paymentInput.Expiry,
                paymentInput.Cvv,
                paymentInput.WalletPhone);

            var booking = await _bookingService.ConfirmBookingAsync(
                user.Id,
                user.FullName,
                user.Email ?? string.Empty,
                user.PhoneNumber ?? string.Empty,
                tripId,
                sourceStationId,
                destinationStationId,
                seatCount,
                payment);

            TempData["SuccessMessage"] = $"Booking {booking.BookingReference} confirmed! {booking.NumberOfSeats} ticket(s) issued & receipt logged.";
            return RedirectToAction(nameof(Details), new { id = booking.Id });
        }
        catch (DomainException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(SelectSeats), new { tripId, sourceStationId, destinationStationId, seatCount });
        }
    }

    [HttpGet]
    public async Task<IActionResult> SelectTransfer(
        int leg1TripId,
        int sourceStationId,
        int transferStationId,
        int leg2TripId,
        int destinationStationId,
        int seatCount)
    {
        try
        {
            var proposal = await _bookingService.GetProposedTransferAllocationAsync(
                leg1TripId, sourceStationId, transferStationId, leg2TripId, destinationStationId, seatCount);
            return View(proposal);
        }
        catch (DomainException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction("Index", "Home");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmTransfer(
        int leg1TripId,
        int sourceStationId,
        int transferStationId,
        int leg2TripId,
        int destinationStationId,
        int seatCount,
        CheckoutPaymentInputModel paymentInput)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        try
        {
            var payment = new PaymentRequestDto(
                paymentInput.PaymentMethod,
                string.IsNullOrWhiteSpace(paymentInput.CardHolderName) ? user.FullName : paymentInput.CardHolderName,
                paymentInput.CardNumber,
                paymentInput.Expiry,
                paymentInput.Cvv,
                paymentInput.WalletPhone);

            var (leg1Booking, leg2Booking) = await _bookingService.ConfirmTransferBookingAsync(
                user.Id,
                user.FullName,
                user.Email ?? string.Empty,
                user.PhoneNumber ?? string.Empty,
                leg1TripId,
                sourceStationId,
                transferStationId,
                leg2TripId,
                destinationStationId,
                seatCount,
                payment);

            TempData["SuccessMessage"] = $"Connecting journey confirmed! Leg 1 ({leg1Booking.BookingReference}) & Leg 2 ({leg2Booking.BookingReference}) issued.";
            return RedirectToAction(nameof(Dashboard));
        }
        catch (DomainException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(SelectTransfer), new
            {
                leg1TripId,
                sourceStationId,
                transferStationId,
                leg2TripId,
                destinationStationId,
                seatCount
            });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var customerId = CurrentUserId;
        var bookings = await _db.Bookings
            .Include(b => b.TrainTrip).ThenInclude(t => t.Train)
            .Include(b => b.TrainTrip).ThenInclude(t => t.Schedules)
            .Include(b => b.SourceStation)
            .Include(b => b.DestinationStation)
            .Include(b => b.Tickets)
            .Where(b => b.CustomerId == customerId)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync();

        var notifications = await _db.NotificationLogs
            .Where(n => n.CustomerId == customerId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(25)
            .ToListAsync();

        var transactions = await _db.PaymentTransactions
            .Where(p => p.CustomerId == customerId)
            .ToListAsync();

        var now = DateTime.Now;
        var vm = new CustomerDashboardViewModel
        {
            Notifications = notifications,
            TotalConfirmedSpend = transactions
                .Where(p => p.TransactionType == PaymentTransactionType.Charge || p.TransactionType == PaymentTransactionType.AdditionalCharge)
                .Sum(p => p.Amount),
            TotalRefunded = transactions
                .Where(p => p.TransactionType == PaymentTransactionType.PartialRefund || p.TransactionType == PaymentTransactionType.FullRefund)
                .Sum(p => p.Amount)
        };

        foreach (var b in bookings)
        {
            if (b.Status == BookingStatus.Cancelled)
            {
                vm.CancelledBookings.Add(b);
                continue;
            }

            var dep = b.TrainTrip.Schedules.FirstOrDefault(s => s.StationId == b.SourceStationId)?.DepartureDateTime ?? b.TrainTrip.DepartureDateTime;
            if (dep >= now)
                vm.UpcomingBookings.Add(b);
            else
                vm.PreviousBookings.Add(b);
        }

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var customerId = CurrentUserId;
        var booking = await _db.Bookings
            .Include(b => b.TrainTrip).ThenInclude(t => t.Train)
            .Include(b => b.TrainTrip).ThenInclude(t => t.Schedules)
            .Include(b => b.SourceStation)
            .Include(b => b.DestinationStation)
            .Include(b => b.Tickets).ThenInclude(t => t.Seat).ThenInclude(s => s.Carriage)
            .Include(b => b.PaymentTransactions)
            .FirstOrDefaultAsync(b => b.Id == id && b.CustomerId == customerId);

        return booking is null ? NotFound() : View(booking);
    }

    [HttpGet]
    public async Task<IActionResult> Ticket(int id)
    {
        var customerId = CurrentUserId;
        var ticket = await _db.Tickets
            .Include(t => t.Booking)
            .Include(t => t.TrainTrip).ThenInclude(tr => tr.Train)
            .Include(t => t.TrainTrip).ThenInclude(tr => tr.Schedules)
            .Include(t => t.SourceStation)
            .Include(t => t.DestinationStation)
            .Include(t => t.Seat).ThenInclude(s => s.Carriage)
            .FirstOrDefaultAsync(t => t.Id == id && t.CustomerId == customerId);

        if (ticket is null) return NotFound();

        var qrPayload = $"RAILOPT|{ticket.TicketNumber}|{ticket.ValidationToken}";
        ViewBag.QrSvg = QrCodeSvgGenerator.GenerateSvg(qrPayload, 180);
        ViewBag.QrPayload = qrPayload;
        return View(ticket);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelTicket(int id, int bookingId)
    {
        try
        {
            await _bookingService.CancelTicketAsync(id, CurrentUserId);
            TempData["SuccessMessage"] = "Selected ticket cancelled, seat released, and partial refund issued.";
        }
        catch (DomainException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }
        return RedirectToAction(nameof(Details), new { id = bookingId });
    }

    [HttpGet]
    public async Task<IActionResult> Modify(int id)
    {
        var customerId = CurrentUserId;
        var booking = await _db.Bookings
            .Include(b => b.TrainTrip).ThenInclude(t => t.Train)
            .Include(b => b.SourceStation)
            .Include(b => b.DestinationStation)
            .FirstOrDefaultAsync(b => b.Id == id && b.CustomerId == customerId);

        if (booking is null) return NotFound();
        if (booking.Status != BookingStatus.Confirmed)
        {
            TempData["ErrorMessage"] = "Only confirmed bookings can be modified.";
            return RedirectToAction(nameof(Details), new { id });
        }

        return View(new ModifyBookingViewModel
        {
            BookingId = booking.Id,
            BookingReference = booking.BookingReference,
            TrainLabel = $"{booking.TrainTrip.Train.TrainNumber} - {booking.TrainTrip.Train.Name}",
            RouteLabel = $"{booking.SourceStation.Name} → {booking.DestinationStation.Name}",
            CurrentSeats = booking.NumberOfSeats,
            NewSeatCount = booking.NumberOfSeats,
            CurrentTotalPrice = booking.TotalPrice
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Modify(ModifyBookingViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        try
        {
            await _bookingService.ModifyBookingSeatsAsync(model.BookingId, CurrentUserId, model.NewSeatCount);
            TempData["SuccessMessage"] = $"Booking updated to {model.NewSeatCount} seat(s).";
            return RedirectToAction(nameof(Details), new { id = model.BookingId });
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Cancel(int id)
    {
        var customerId = CurrentUserId;
        var booking = await _db.Bookings
            .Include(b => b.TrainTrip).ThenInclude(t => t.Train)
            .Include(b => b.SourceStation)
            .Include(b => b.DestinationStation)
            .FirstOrDefaultAsync(b => b.Id == id && b.CustomerId == customerId);

        if (booking is null) return NotFound();
        return View(booking);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelConfirmed(int id)
    {
        try
        {
            await _bookingService.CancelBookingAsync(id, CurrentUserId);
            TempData["SuccessMessage"] = "Booking cancelled, seats released, and full refund issued.";
        }
        catch (DomainException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }
        return RedirectToAction(nameof(Dashboard));
    }
}
