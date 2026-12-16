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

    public BookingService(IRailOptDbContext db, IOptions<RailOptSettings> settings)
    {
        _db = db;
        _settings = settings.Value;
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

    public async Task<Booking> ConfirmBookingAsync(
        string customerId,
        string customerName,
        string customerEmail,
        string customerPhone,
        int trainTripId,
        int sourceStationId,
        int destinationStationId,
        int seatCount,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(customerId))
            throw new DomainException("Authenticated customer identity is required.");
        if (seatCount <= 0)
            throw new DomainException("Number of seats must be at least 1.");

        await using var tx = await _db.BeginTransactionAsync(ct);
        await _db.AcquireTripLockAsync(trainTripId, ct);

        var trip = await _db.TrainTrips
            .Include(t => t.Train).ThenInclude(tr => tr.Carriages).ThenInclude(c => c.Seats)
            .Include(t => t.Schedules)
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

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return booking;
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
                booking.Tickets.Add(ticket);
            }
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

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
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
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.CustomerId == customerId, ct)
            ?? throw new DomainException("Booking not found.");

        if (booking.Status == BookingStatus.Cancelled)
            throw new DomainException("This booking is already cancelled.");

        var srcSchedule = booking.TrainTrip.Schedules.First(s => s.StationId == booking.SourceStationId);
        if (srcSchedule.DepartureDateTime.HasValue && srcSchedule.DepartureDateTime.Value <= DateTime.Now)
            throw new DomainException("Cannot cancel a booking after the train has departed.");

        var now = DateTime.UtcNow;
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

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
