using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RailOpt.Application.DTOs;
using RailOpt.Application.Interfaces;
using RailOpt.Application.Options;
using RailOpt.Domain.Enums;
using RailOpt.Domain.Rules;

namespace RailOpt.Application.Services;

public class TripSearchService
{
    private readonly IRailOptDbContext _db;
    private readonly RailOptSettings _settings;

    public TripSearchService(IRailOptDbContext db, IOptions<RailOptSettings> settings)
    {
        _db = db;
        _settings = settings.Value;
    }

    public async Task<List<TripSearchResultDto>> SearchTripsAsync(
        int sourceStationId,
        int destinationStationId,
        DateTime travelDate,
        int seatCount,
        CancellationToken ct = default)
    {
        if (sourceStationId == destinationStationId)
            throw new DomainException("Source and destination stations must be different.");
        if (seatCount <= 0)
            throw new DomainException("Number of seats must be at least 1.");

        var targetDate = travelDate.Date;
        var nextDate = targetDate.AddDays(1);

        // Load candidate trips that have schedules for both stations on the route
        var trips = await _db.TrainTrips
            .Include(t => t.Train).ThenInclude(tr => tr.Carriages).ThenInclude(c => c.Seats)
            .Include(t => t.Route)
            .Include(t => t.Schedules).ThenInclude(s => s.Station)
            .Include(t => t.SeatReservations.Where(r => r.Status == ReservationStatus.Active))
            .Where(t => t.Status != TripStatus.Cancelled && t.Status != TripStatus.Completed)
            .Where(t => t.Schedules.Any(s => s.StationId == sourceStationId && s.DepartureDateTime.HasValue && s.DepartureDateTime.Value >= targetDate && s.DepartureDateTime.Value < nextDate))
            .Where(t => t.Schedules.Any(s => s.StationId == destinationStationId))
            .ToListAsync(ct);

        var results = new List<TripSearchResultDto>();

        foreach (var trip in trips)
        {
            var srcSchedule = trip.Schedules.FirstOrDefault(s => s.StationId == sourceStationId);
            var dstSchedule = trip.Schedules.FirstOrDefault(s => s.StationId == destinationStationId);
            if (srcSchedule is null || dstSchedule is null || !srcSchedule.DepartureDateTime.HasValue)
                continue;

            // Enforce correct route direction
            if (srcSchedule.Sequence >= dstSchedule.Sequence)
                continue;

            var allActiveSeats = trip.Train.Carriages
                .SelectMany(c => c.Seats)
                .Where(s => s.IsActive)
                .ToList();

            var unavailableSeatIds = trip.SeatReservations
                .Where(r => r.Status == ReservationStatus.Active &&
                            SegmentOverlapRules.IntervalsOverlap(r.StartSequence, r.EndSequence, srcSchedule.Sequence, dstSchedule.Sequence))
                .Select(r => r.SeatId)
                .ToHashSet();

            var availableCount = allActiveSeats.Count(s => !unavailableSeatIds.Contains(s.Id));
            if (availableCount < seatCount)
                continue;

            var journeyDistance = dstSchedule.CumulativeDistanceKm - srcSchedule.CumulativeDistanceKm;
            var price = PricingRules.CalculateTicketPrice(journeyDistance, _settings.PricePerKm);
            var departureTime = srcSchedule.DepartureDateTime.Value;
            var arrivalTime = dstSchedule.ArrivalDateTime;

            results.Add(new TripSearchResultDto(
                trip.Id,
                trip.Train.TrainNumber,
                trip.Train.Name,
                trip.Route.Code,
                trip.Route.Name,
                srcSchedule.StationId,
                srcSchedule.Station.Name,
                dstSchedule.StationId,
                dstSchedule.Station.Name,
                srcSchedule.Sequence,
                dstSchedule.Sequence,
                departureTime,
                arrivalTime,
                (arrivalTime - departureTime).TotalMinutes,
                journeyDistance,
                price,
                availableCount,
                trip.Status));
        }

        return results;
    }
}
