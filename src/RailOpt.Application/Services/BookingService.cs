using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RailOpt.Application.DTOs;
using RailOpt.Application.Interfaces;
using RailOpt.Application.Options;
using RailOpt.Domain.Entities;
using RailOpt.Domain.Enums;
using RailOpt.Domain.Rules;

namespace RailOpt.Application.Services;

public class BookingService
{
    private readonly IRailOptDbContext _db;
    private readonly RailOptSettings _settings;
    private readonly INotificationService? _notificationService;

    public BookingService(
        IRailOptDbContext db,
        IOptions<RailOptSettings> settings,
        INotificationService? notificationService = null)
    {
        _db = db;
        _settings = settings.Value;
        _notificationService = notificationService;
    }

    public async Task<ProposedAllocationDto> GetProposedAllocationAsync(
        int trainTripId,
        int sourceStationId,
        int destinationStationId,
        int seatCount,
        CancellationToken ct = default)
    {
        if (seatCount <= 0)
            throw new DomainException("Number of seats must be at least 1.");

        var trip = await _db.TrainTrips
            .Include(t => t.Train).ThenInclude(tr => tr.Carriages).ThenInclude(c => c.Seats)
            .Include(t => t.Route)
            .Include(t => t.Schedules).ThenInclude(s => s.Station)
            .Include(t => t.SeatReservations.Where(r => r.Status == ReservationStatus.Active))
            .FirstOrDefaultAsync(t => t.Id == trainTripId, ct)
            ?? throw new DomainException("Train trip not found.");

        var src = trip.Schedules.FirstOrDefault(s => s.StationId == sourceStationId)
            ?? throw new DomainException("Source station is not on this trip's route.");
        var dst = trip.Schedules.FirstOrDefault(s => s.StationId == destinationStationId)
            ?? throw new DomainException("Destination station is not on this trip's route.");

        SegmentOverlapRules.ValidateSegment(src.Sequence, dst.Sequence);
        if (!src.DepartureDateTime.HasValue)
            throw new DomainException("Invalid departure schedule at source station.");

        var unavailableSeatIds = trip.SeatReservations
            .Where(r => r.Status == ReservationStatus.Active &&
                        SegmentOverlapRules.IntervalsOverlap(r.StartSequence, r.EndSequence, src.Sequence, dst.Sequence))
            .Select(r => r.SeatId)
            .ToHashSet();

        var orderedSeats = trip.Train.Carriages
            .SelectMany(c => c.Seats.Select(s => new { c.CarriageNumber, Seat = s }))
            .Where(x => x.Seat.IsActive)
            .OrderBy(x => x.Seat.SeatNumber)
            .ToList();

        var availableSeats = orderedSeats.Where(x => !unavailableSeatIds.Contains(x.Seat.Id)).ToList();
        if (availableSeats.Count < seatCount)
            throw new DomainException($"Only {availableSeats.Count} seat(s) available for this segment, but {seatCount} requested.");

        var proposedSeatIds = availableSeats.Take(seatCount).Select(x => x.Seat.Id).ToHashSet();

        var allLayout = orderedSeats.Select(x => new SeatLayoutItemDto(
            x.Seat.Id,
            x.CarriageNumber,
            x.Seat.SeatNumber,
            x.Seat.RowNumber,
            x.Seat.ColumnNumber,
            x.Seat.SeatType,
            IsAvailable: !unavailableSeatIds.Contains(x.Seat.Id),
            IsProposed: proposedSeatIds.Contains(x.Seat.Id))).ToList();

        var selectedLayout = allLayout.Where(s => s.IsProposed).ToList();

        var journeyDistance = dst.CumulativeDistanceKm - src.CumulativeDistanceKm;
        var ticketPrice = PricingRules.CalculateTicketPrice(journeyDistance, _settings.PricePerKm);

        var tripDto = new TripSearchResultDto(
            trip.Id,
            trip.Train.TrainNumber,
            trip.Train.Name,
            trip.Route.Code,
            trip.Route.Name,
            src.StationId,
            src.Station.Name,
            dst.StationId,
            dst.Station.Name,
            src.Sequence,
            dst.Sequence,
            src.DepartureDateTime.Value,
            dst.ArrivalDateTime,
            (dst.ArrivalDateTime - src.DepartureDateTime.Value).TotalMinutes,
            journeyDistance,
            ticketPrice,
            availableSeats.Count,
            trip.Status);

        return new ProposedAllocationDto(tripDto, seatCount, selectedLayout, allLayout, ticketPrice * seatCount);
    }

    public async Task<ProposedTransferAllocationDto> GetProposedTransferAllocationAsync(
        int leg1TripId,
        int sourceStationId,
        int transferStationId,
        int leg2TripId,
        int destinationStationId,
        int seatCount,
        CancellationToken ct = default)
    {
        if (leg1TripId == leg2TripId)
            throw new DomainException("Transfer journeys require two distinct train trips.");

        var leg1 = await GetProposedAllocationAsync(leg1TripId, sourceStationId, transferStationId, seatCount, ct);
        var leg2 = await GetProposedAllocationAsync(leg2TripId, transferStationId, destinationStationId, seatCount, ct);

        var layoverMinutes = (leg2.Trip.DepartureTime - leg1.Trip.ArrivalTime).TotalMinutes;
        if (layoverMinutes < _settings.MinTransferLayoverMinutes)
            throw new DomainException($"Layover ({layoverMinutes:N0} min) is below the minimum {_settings.MinTransferLayoverMinutes} minutes required.");

        return new ProposedTransferAllocationDto(
            leg1,
            leg2,
            leg1.Trip.DestinationStationName,
            layoverMinutes,
            leg1.TotalPrice + leg2.TotalPrice);
    }

    public async Task<Booking> ConfirmBookingAsync(
        string customerId,
        string customerName,
        string customerEmail,
        string customerPhone,
        int trainTripId,
        int sourceStationId,
        int destinationStationId,
        int seatCount,
        PaymentRequestDto? payment = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(customerId))
            throw new DomainException("Authenticated customer identity is required.");
        if (seatCount <= 0)
            throw new DomainException("Number of seats must be at least 1.");

        var effectivePayment = payment ?? new PaymentRequestDto(PaymentMethod.SimulatedStripe, customerName, null, null, null, null);
        var cardLast4 = PaymentValidationRules.ValidatePaymentInput(
            effectivePayment.Method,
            effectivePayment.CardNumber,
            effectivePayment.Expiry,
            effectivePayment.Cvv,
            effectivePayment.WalletPhone);

        await using var tx = await _db.BeginTransactionAsync(ct);
        await _db.AcquireTripLockAsync(trainTripId, ct);

        var trip = await _db.TrainTrips
            .Include(t => t.Train).ThenInclude(tr => tr.Carriages).ThenInclude(c => c.Seats)
            .Include(t => t.Schedules).ThenInclude(s => s.Station)
            .FirstOrDefaultAsync(t => t.Id == trainTripId, ct)
            ?? throw new DomainException("Train trip not found.");

        if (trip.Status == TripStatus.Cancelled || trip.Status == TripStatus.Completed)
            throw new DomainException("This trip is no longer open for booking.");

        var src = trip.Schedules.FirstOrDefault(s => s.StationId == sourceStationId)
            ?? throw new DomainException("Source station not found on trip route.");
        var dst = trip.Schedules.FirstOrDefault(s => s.StationId == destinationStationId)
            ?? throw new DomainException("Destination station not found on trip route.");

        SegmentOverlapRules.ValidateSegment(src.Sequence, dst.Sequence);

        // Revalidate availability inside transaction
        var activeReservations = await _db.SeatReservations
            .Where(r => r.TrainTripId == trainTripId && r.Status == ReservationStatus.Active)
            .ToListAsync(ct);

        var unavailableSeatIds = activeReservations
            .Where(r => SegmentOverlapRules.IntervalsOverlap(r.StartSequence, r.EndSequence, src.Sequence, dst.Sequence))
            .Select(r => r.SeatId)
            .ToHashSet();

        var availableSeats = trip.Train.Carriages
            .SelectMany(c => c.Seats)
            .Where(s => s.IsActive && !unavailableSeatIds.Contains(s.Id))
            .OrderBy(s => s.SeatNumber)
            .Take(seatCount)
            .ToList();

        if (availableSeats.Count < seatCount)
            throw new DomainException("Requested seats are no longer available. Please review the updated seat availability.");

        var journeyDistance = dst.CumulativeDistanceKm - src.CumulativeDistanceKm;
        var ticketPrice = PricingRules.CalculateTicketPrice(journeyDistance, _settings.PricePerKm);
        var now = DateTime.UtcNow;

        var booking = new Booking
        {
            BookingReference = $"RB-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            CustomerId = customerId,
            CustomerNameSnapshot = customerName,
            CustomerEmailSnapshot = customerEmail,
            CustomerPhoneSnapshot = customerPhone,
            TrainTripId = trainTripId,
            SourceStationId = sourceStationId,
            DestinationStationId = destinationStationId,
            SourceSequence = src.Sequence,
            DestinationSequence = dst.Sequence,
            NumberOfSeats = seatCount,
            TotalPrice = ticketPrice * seatCount,
            Status = BookingStatus.Confirmed,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Bookings.Add(booking);
        await _db.SaveChangesAsync(ct);

        foreach (var seat in availableSeats)
        {
            var reservation = new SeatReservation
            {
                BookingId = booking.Id,
                TrainTripId = trainTripId,
                SeatId = seat.Id,
                StartSequence = src.Sequence,
                EndSequence = dst.Sequence,
                Status = ReservationStatus.Active
            };
            _db.SeatReservations.Add(reservation);
            await _db.SaveChangesAsync(ct);

            var ticket = new Ticket
            {
                TicketNumber = $"TKT-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
                ValidationToken = GenerateValidationToken(),
                BookingId = booking.Id,
                CustomerId = customerId,
                TrainTripId = trainTripId,
                SeatReservationId = reservation.Id,
                SeatId = seat.Id,
                SourceStationId = sourceStationId,
                DestinationStationId = destinationStationId,
                Price = ticketPrice,
                Status = TicketStatus.Active,
                IssuedAt = now
            };
            _db.Tickets.Add(ticket);
        }

        _db.PaymentTransactions.Add(new PaymentTransaction
        {
            TransactionReference = $"PAY-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            BookingId = booking.Id,
            CustomerId = customerId,
            Amount = booking.TotalPrice,
            Currency = "EGP",
            PaymentMethod = effectivePayment.Method,
            CardLast4 = cardLast4,
            Status = PaymentStatus.Succeeded,
            TransactionType = PaymentTransactionType.Charge,
            ProviderReference = $"ch_{Guid.NewGuid().ToString("N")[..14]}",
            Notes = $"Initial booking charge for {seatCount} seat(s) on {trip.Train.TrainNumber}",
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await DispatchNotificationAsync(
            booking.Id,
            customerId,
            customerEmail,
            customerPhone,
            NotificationEventType.BookingConfirmed,
            $"Booking Confirmed: {booking.BookingReference}",
            $"Your booking {booking.BookingReference} on {trip.Train.TrainNumber} ({src.Station.Name} -> {dst.Station.Name}, {seatCount} seat(s), {booking.TotalPrice:N2} EGP) is confirmed.",
            ct);

        return booking;
    }

    public async Task<(Booking Leg1Booking, Booking Leg2Booking)> ConfirmTransferBookingAsync(
        string customerId,
        string customerName,
        string customerEmail,
        string customerPhone,
        int leg1TripId,
        int sourceStationId,
        int transferStationId,
        int leg2TripId,
        int destinationStationId,
        int seatCount,
        PaymentRequestDto? payment = null,
        CancellationToken ct = default)
    {
        if (leg1TripId == leg2TripId)
            throw new DomainException("Transfer journeys require two distinct train trips.");

        // Validate payment upfront before opening transactions
        var effectivePayment = payment ?? new PaymentRequestDto(PaymentMethod.SimulatedStripe, customerName, null, null, null, null);
        PaymentValidationRules.ValidatePaymentInput(
            effectivePayment.Method,
            effectivePayment.CardNumber,
            effectivePayment.Expiry,
            effectivePayment.Cvv,
            effectivePayment.WalletPhone);

        var leg1Booking = await ConfirmBookingAsync(
            customerId, customerName, customerEmail, customerPhone,
            leg1TripId, sourceStationId, transferStationId, seatCount,
            effectivePayment, ct);

        try
        {
            var leg2Booking = await ConfirmBookingAsync(
                customerId, customerName, customerEmail, customerPhone,
                leg2TripId, transferStationId, destinationStationId, seatCount,
                effectivePayment, ct);

            return (leg1Booking, leg2Booking);
        }
        catch
        {
            // Compensating rollback so customer is never left with a half-booked transfer itinerary
            await CancelBookingAsync(leg1Booking.Id, customerId, ct);
            throw;
        }
    }

    public async Task ModifyBookingSeatsAsync(int bookingId, string customerId, int newSeatCount, CancellationToken ct = default)
    {
        if (newSeatCount <= 0)
            throw new DomainException("Seat count must be at least 1. Use cancellation to cancel the entire booking.");

        var bookingMeta = await _db.Bookings
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.CustomerId == customerId, ct)
            ?? throw new DomainException("Booking not found.");

        await using var tx = await _db.BeginTransactionAsync(ct);
        await _db.AcquireTripLockAsync(bookingMeta.TrainTripId, ct);

        var booking = await _db.Bookings
            .Include(b => b.TrainTrip).ThenInclude(t => t.Train).ThenInclude(tr => tr.Carriages).ThenInclude(c => c.Seats)
            .Include(b => b.TrainTrip).ThenInclude(t => t.Schedules)
            .Include(b => b.Tickets)
            .Include(b => b.SeatReservations)
            .Include(b => b.PaymentTransactions)
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.CustomerId == customerId, ct)
            ?? throw new DomainException("Booking not found.");

        if (booking.Status != BookingStatus.Confirmed)
            throw new DomainException("Only confirmed bookings can be modified.");

        var srcSchedule = booking.TrainTrip.Schedules.First(s => s.StationId == booking.SourceStationId);
        var dstSchedule = booking.TrainTrip.Schedules.First(s => s.StationId == booking.DestinationStationId);
        if (srcSchedule.DepartureDateTime.HasValue && srcSchedule.DepartureDateTime.Value <= DateTime.Now)
            throw new DomainException("Cannot modify a booking after the train has departed.");

        if (newSeatCount == booking.NumberOfSeats)
        {
            await tx.CommitAsync(ct);
            return;
        }

        var now = DateTime.UtcNow;
        var previousTotal = booking.TotalPrice;
        var previousSeats = booking.NumberOfSeats;
        var lastPayment = booking.PaymentTransactions.OrderByDescending(p => p.CreatedAt).FirstOrDefault();

        if (newSeatCount > booking.NumberOfSeats)
        {
            var delta = newSeatCount - booking.NumberOfSeats;

            var activeTripReservations = await _db.SeatReservations
                .Where(r => r.TrainTripId == booking.TrainTripId && r.Status == ReservationStatus.Active)
                .ToListAsync(ct);

            var unavailableSeatIds = activeTripReservations
                .Where(r => SegmentOverlapRules.IntervalsOverlap(r.StartSequence, r.EndSequence, booking.SourceSequence, booking.DestinationSequence))
                .Select(r => r.SeatId)
                .ToHashSet();

            var additionalSeats = booking.TrainTrip.Train.Carriages
                .SelectMany(c => c.Seats)
                .Where(s => s.IsActive && !unavailableSeatIds.Contains(s.Id))
                .OrderBy(s => s.SeatNumber)
                .Take(delta)
                .ToList();

            if (additionalSeats.Count < delta)
                throw new DomainException($"Only {additionalSeats.Count} additional seat(s) available; cannot increase to {newSeatCount}.");

            var journeyDistance = dstSchedule.CumulativeDistanceKm - srcSchedule.CumulativeDistanceKm;
            var newTicketPrice = PricingRules.CalculateTicketPrice(journeyDistance, _settings.PricePerKm);

            foreach (var seat in additionalSeats)
            {
                var reservation = new SeatReservation
                {
                    BookingId = booking.Id,
                    TrainTripId = booking.TrainTripId,
                    SeatId = seat.Id,
                    StartSequence = booking.SourceSequence,
                    EndSequence = booking.DestinationSequence,
                    Status = ReservationStatus.Active
                };
                _db.SeatReservations.Add(reservation);
                await _db.SaveChangesAsync(ct);

                var ticket = new Ticket
                {
                    TicketNumber = $"TKT-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
                    ValidationToken = GenerateValidationToken(),
                    BookingId = booking.Id,
                    CustomerId = customerId,
                    TrainTripId = booking.TrainTripId,
                    SeatReservationId = reservation.Id,
                    SeatId = seat.Id,
                    SourceStationId = booking.SourceStationId,
                    DestinationStationId = booking.DestinationStationId,
                    Price = newTicketPrice,
                    Status = TicketStatus.Active,
                    IssuedAt = now
                };
                _db.Tickets.Add(ticket);
            }
            await _db.SaveChangesAsync(ct);
        }
        else
        {
            // Decreasing seats: retain earliest active tickets deterministically
            var activeTickets = booking.Tickets
                .Where(t => t.Status == TicketStatus.Active)
                .OrderBy(t => t.IssuedAt)
                .ThenBy(t => t.Id)
                .ToList();

            var ticketsToCancel = activeTickets.Skip(newSeatCount).ToList();
            var reservationIdsToRelease = ticketsToCancel.Select(t => t.SeatReservationId).ToHashSet();

            foreach (var ticket in ticketsToCancel)
            {
                ticket.Status = TicketStatus.Cancelled;
                ticket.CancelledAt = now;
            }

            foreach (var res in booking.SeatReservations.Where(r => reservationIdsToRelease.Contains(r.Id)))
            {
                res.Status = ReservationStatus.Released;
            }
        }

        booking.NumberOfSeats = newSeatCount;
        booking.TotalPrice = booking.Tickets.Where(t => t.Status == TicketStatus.Active).Sum(t => t.Price);
        booking.UpdatedAt = now;

        var priceDelta = booking.TotalPrice - previousTotal;
        if (priceDelta != 0m)
        {
            var isIncrease = priceDelta > 0m;
            _db.PaymentTransactions.Add(new PaymentTransaction
            {
                TransactionReference = $"PAY-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
                BookingId = booking.Id,
                CustomerId = customerId,
                Amount = Math.Abs(priceDelta),
                Currency = "EGP",
                PaymentMethod = lastPayment?.PaymentMethod ?? PaymentMethod.SimulatedStripe,
                CardLast4 = lastPayment?.CardLast4 ?? "SIMU",
                Status = isIncrease ? PaymentStatus.Succeeded : PaymentStatus.Refunded,
                TransactionType = isIncrease ? PaymentTransactionType.AdditionalCharge : PaymentTransactionType.PartialRefund,
                ProviderReference = $"{(isIncrease ? "ch" : "re")}_{Guid.NewGuid().ToString("N")[..14]}",
                Notes = $"Seat modification from {previousSeats} to {newSeatCount} seat(s)",
                CreatedAt = now
            });
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await DispatchNotificationAsync(
            booking.Id,
            customerId,
            booking.CustomerEmailSnapshot,
            booking.CustomerPhoneSnapshot,
            NotificationEventType.BookingModified,
            $"Booking Modified: {booking.BookingReference}",
            $"Your booking {booking.BookingReference} has been updated from {previousSeats} to {newSeatCount} seat(s). New total: {booking.TotalPrice:N2} EGP.",
            ct);
    }

    public async Task CancelTicketAsync(int ticketId, string customerId, CancellationToken ct = default)
    {
        var ticketMeta = await _db.Tickets
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == ticketId && t.CustomerId == customerId, ct)
            ?? throw new DomainException("Ticket not found.");

        await using var tx = await _db.BeginTransactionAsync(ct);
        await _db.AcquireTripLockAsync(ticketMeta.TrainTripId, ct);

        var booking = await _db.Bookings
            .Include(b => b.TrainTrip).ThenInclude(t => t.Schedules)
            .Include(b => b.Tickets)
            .Include(b => b.SeatReservations)
            .Include(b => b.PaymentTransactions)
            .FirstOrDefaultAsync(b => b.Id == ticketMeta.BookingId && b.CustomerId == customerId, ct)
            ?? throw new DomainException("Booking not found.");

        if (booking.Status == BookingStatus.Cancelled)
            throw new DomainException("This booking is already cancelled.");

        var ticket = booking.Tickets.FirstOrDefault(t => t.Id == ticketId)
            ?? throw new DomainException("Ticket not found.");

        if (ticket.Status == TicketStatus.Cancelled)
            throw new DomainException("This ticket is already cancelled.");

        var srcSchedule = booking.TrainTrip.Schedules.First(s => s.StationId == booking.SourceStationId);
        if (srcSchedule.DepartureDateTime.HasValue && srcSchedule.DepartureDateTime.Value <= DateTime.Now)
            throw new DomainException("Cannot cancel a ticket after the train has departed.");

        var now = DateTime.UtcNow;
        ticket.Status = TicketStatus.Cancelled;
        ticket.CancelledAt = now;

        var reservation = booking.SeatReservations.FirstOrDefault(r => r.Id == ticket.SeatReservationId);
        if (reservation is not null)
        {
            reservation.Status = ReservationStatus.Released;
        }

        var remainingActiveTickets = booking.Tickets.Where(t => t.Status == TicketStatus.Active).ToList();
        booking.NumberOfSeats = remainingActiveTickets.Count;
        booking.TotalPrice = remainingActiveTickets.Sum(t => t.Price);
        booking.UpdatedAt = now;

        var isFullCancel = remainingActiveTickets.Count == 0;
        if (isFullCancel)
        {
            booking.Status = BookingStatus.Cancelled;
            booking.CancelledAt = now;
        }

        var lastPayment = booking.PaymentTransactions.OrderByDescending(p => p.CreatedAt).FirstOrDefault();
        _db.PaymentTransactions.Add(new PaymentTransaction
        {
            TransactionReference = $"PAY-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            BookingId = booking.Id,
            CustomerId = customerId,
            Amount = ticket.Price,
            Currency = "EGP",
            PaymentMethod = lastPayment?.PaymentMethod ?? PaymentMethod.SimulatedStripe,
            CardLast4 = lastPayment?.CardLast4 ?? "SIMU",
            Status = PaymentStatus.Refunded,
            TransactionType = isFullCancel ? PaymentTransactionType.FullRefund : PaymentTransactionType.PartialRefund,
            ProviderReference = $"re_{Guid.NewGuid().ToString("N")[..14]}",
            Notes = $"Refund for cancelled ticket {ticket.TicketNumber}",
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await DispatchNotificationAsync(
            booking.Id,
            customerId,
            booking.CustomerEmailSnapshot,
            booking.CustomerPhoneSnapshot,
            isFullCancel ? NotificationEventType.BookingCancelled : NotificationEventType.TicketCancelled,
            $"Ticket Cancelled: {ticket.TicketNumber}",
            $"Ticket {ticket.TicketNumber} under booking {booking.BookingReference} was cancelled. Refund of {ticket.Price:N2} EGP issued. Remaining active seats: {booking.NumberOfSeats}.",
            ct);
    }

    public async Task CancelBookingAsync(int bookingId, string customerId, CancellationToken ct = default)
    {
        var bookingMeta = await _db.Bookings
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.CustomerId == customerId, ct)
            ?? throw new DomainException("Booking not found.");

        await using var tx = await _db.BeginTransactionAsync(ct);
        await _db.AcquireTripLockAsync(bookingMeta.TrainTripId, ct);

        var booking = await _db.Bookings
            .Include(b => b.TrainTrip).ThenInclude(t => t.Schedules)
            .Include(b => b.Tickets)
            .Include(b => b.SeatReservations)
            .Include(b => b.PaymentTransactions)
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.CustomerId == customerId, ct)
            ?? throw new DomainException("Booking not found.");

        if (booking.Status == BookingStatus.Cancelled)
            throw new DomainException("This booking is already cancelled.");

        var srcSchedule = booking.TrainTrip.Schedules.First(s => s.StationId == booking.SourceStationId);
        if (srcSchedule.DepartureDateTime.HasValue && srcSchedule.DepartureDateTime.Value <= DateTime.Now)
            throw new DomainException("Cannot cancel a booking after the train has departed.");

        var now = DateTime.UtcNow;
        var refundAmount = booking.Tickets.Where(t => t.Status == TicketStatus.Active).Sum(t => t.Price);

        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAt = now;
        booking.UpdatedAt = now;

        foreach (var ticket in booking.Tickets.Where(t => t.Status == TicketStatus.Active))
        {
            ticket.Status = TicketStatus.Cancelled;
            ticket.CancelledAt = now;
        }

        foreach (var res in booking.SeatReservations.Where(r => r.Status == ReservationStatus.Active))
        {
            res.Status = ReservationStatus.Released;
        }

        if (refundAmount > 0m)
        {
            var lastPayment = booking.PaymentTransactions.OrderByDescending(p => p.CreatedAt).FirstOrDefault();
            _db.PaymentTransactions.Add(new PaymentTransaction
            {
                TransactionReference = $"PAY-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
                BookingId = booking.Id,
                CustomerId = customerId,
                Amount = refundAmount,
                Currency = "EGP",
                PaymentMethod = lastPayment?.PaymentMethod ?? PaymentMethod.SimulatedStripe,
                CardLast4 = lastPayment?.CardLast4 ?? "SIMU",
                Status = PaymentStatus.Refunded,
                TransactionType = PaymentTransactionType.FullRefund,
                ProviderReference = $"re_{Guid.NewGuid().ToString("N")[..14]}",
                Notes = $"Full refund for cancelled booking {booking.BookingReference}",
                CreatedAt = now
            });
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await DispatchNotificationAsync(
            booking.Id,
            customerId,
            booking.CustomerEmailSnapshot,
            booking.CustomerPhoneSnapshot,
            NotificationEventType.BookingCancelled,
            $"Booking Cancelled: {booking.BookingReference}",
            $"Your booking {booking.BookingReference} has been cancelled and {refundAmount:N2} EGP has been refunded.",
            ct);
    }

    public async Task<TicketVerificationResultDto> VerifyTicketAsync(string rawCode, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            return new TicketVerificationResultDto(false, false, "Invalid", "Please enter or scan a ticket number or QR payload.", null, null, null, null, null, null, null, null, null, null, null);
        }

        var trimmed = rawCode.Trim();
        var lookupToken = trimmed;
        var lookupNumber = trimmed;

        // Support full QR payload format: RAILOPT|{TicketNumber}|{ValidationToken}
        if (trimmed.StartsWith("RAILOPT|", StringComparison.OrdinalIgnoreCase))
        {
            var parts = trimmed.Split('|', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 3)
            {
                lookupNumber = parts[1].Trim();
                lookupToken = parts[2].Trim();
            }
        }

        var ticket = await _db.Tickets
            .Include(t => t.Booking)
            .Include(t => t.TrainTrip).ThenInclude(tr => tr.Train)
            .Include(t => t.TrainTrip).ThenInclude(tr => tr.Schedules)
            .Include(t => t.SourceStation)
            .Include(t => t.DestinationStation)
            .Include(t => t.Seat).ThenInclude(s => s.Carriage)
            .FirstOrDefaultAsync(t =>
                t.ValidationToken == lookupToken ||
                t.TicketNumber == lookupNumber, ct);

        if (ticket is null)
        {
            return new TicketVerificationResultDto(
                false, false, "Not Found",
                $"No ticket matched '{trimmed}'.",
                null, null, null, null, null, null, null, null, null, null, null);
        }

        // If QR payload carried both TicketNumber and ValidationToken, ensure they match the same ticket
        if (trimmed.StartsWith("RAILOPT|", StringComparison.OrdinalIgnoreCase) &&
            (!string.Equals(ticket.TicketNumber, lookupNumber, StringComparison.OrdinalIgnoreCase) ||
             !string.Equals(ticket.ValidationToken, lookupToken, StringComparison.OrdinalIgnoreCase)))
        {
            return new TicketVerificationResultDto(
                false, false, "Tampered",
                "QR payload mismatch: ticket number and validation token do not match.",
                ticket.TicketNumber, ticket.ValidationToken, ticket.Booking.BookingReference,
                ticket.Booking.CustomerNameSnapshot, null, null, null, null, null, ticket.Price, ticket.Status);
        }

        var srcSchedule = ticket.TrainTrip.Schedules.FirstOrDefault(s => s.StationId == ticket.SourceStationId);
        var dstSchedule = ticket.TrainTrip.Schedules.FirstOrDefault(s => s.StationId == ticket.DestinationStationId);
        var trainLabel = $"{ticket.TrainTrip.Train.TrainNumber} — {ticket.TrainTrip.Train.Name}";
        var routeLabel = $"{ticket.SourceStation.Name} ({ticket.SourceStation.Code}) → {ticket.DestinationStation.Name} ({ticket.DestinationStation.Code})";
        var seatLabel = $"Carriage {ticket.Seat.Carriage.CarriageNumber} • Seat #{ticket.Seat.SeatNumber} (Row {ticket.Seat.RowNumber}, Col {ticket.Seat.ColumnNumber})";

        var isValid = ticket.Status == TicketStatus.Active &&
                      ticket.Booking.Status == BookingStatus.Confirmed &&
                      ticket.TrainTrip.Status != TripStatus.Cancelled;

        var statusBadge = isValid ? "Valid for Boarding" : (ticket.Status == TicketStatus.Cancelled ? "Cancelled Ticket" : "Trip Cancelled");
        var message = isValid
            ? "Ticket verified. Passenger is cleared for boarding."
            : "This ticket is inactive or cancelled and cannot be used for boarding.";

        return new TicketVerificationResultDto(
            true,
            isValid,
            statusBadge,
            message,
            ticket.TicketNumber,
            ticket.ValidationToken,
            ticket.Booking.BookingReference,
            ticket.Booking.CustomerNameSnapshot,
            trainLabel,
            routeLabel,
            seatLabel,
            srcSchedule?.DepartureDateTime,
            dstSchedule?.ArrivalDateTime,
            ticket.Price,
            ticket.Status);
    }

    private async Task DispatchNotificationAsync(
        int bookingId,
        string customerId,
        string email,
        string phone,
        NotificationEventType eventType,
        string subject,
        string message,
        CancellationToken ct)
    {
        if (_notificationService is null)
            return;

        await _notificationService.NotifyBookingEventAsync(
            bookingId, customerId, email, phone, eventType, subject, message, ct);
    }

    private static string GenerateValidationToken()
        => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
}
