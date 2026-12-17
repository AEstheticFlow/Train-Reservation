using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RailOpt.Application.DTOs;
using RailOpt.Application.Interfaces;
using RailOpt.Application.Options;
using RailOpt.Domain.Entities;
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
            var dto = BuildSegmentResult(trip, sourceStationId, destinationStationId, seatCount);
            if (dto is not null)
                results.Add(dto);
        }

        return results;
    }

    public async Task<List<TransferJourneyResultDto>> SearchTransferJourneysAsync(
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
        var windowEnd = targetDate.AddDays(1).AddMinutes(_settings.MaxTransferLayoverMinutes);

        // Load active trips departing on travelDate (or arriving into transfer window)
        var trips = await _db.TrainTrips
            .Include(t => t.Train).ThenInclude(tr => tr.Carriages).ThenInclude(c => c.Seats)
            .Include(t => t.Route)
            .Include(t => t.Schedules).ThenInclude(s => s.Station)
            .Include(t => t.SeatReservations.Where(r => r.Status == ReservationStatus.Active))
            .Where(t => t.Status != TripStatus.Cancelled && t.Status != TripStatus.Completed)
            .Where(t => t.DepartureDateTime >= targetDate.AddDays(-1) && t.DepartureDateTime <= windowEnd)
            .ToListAsync(ct);

        var firstLegCandidates = trips
            .Where(t => t.Schedules.Any(s =>
                s.StationId == sourceStationId &&
                s.DepartureDateTime.HasValue &&
                s.DepartureDateTime.Value >= targetDate &&
                s.DepartureDateTime.Value < targetDate.AddDays(1)))
            .ToList();

        var secondLegCandidates = trips
            .Where(t => t.Schedules.Any(s => s.StationId == destinationStationId))
            .ToList();

        var minLayover = _settings.MinTransferLayoverMinutes;
        var maxLayover = _settings.MaxTransferLayoverMinutes;
        var transfers = new List<TransferJourneyResultDto>();
        var seenPairs = new HashSet<(int Leg1TripId, int Leg2TripId, int HubId)>();

        foreach (var t1 in firstLegCandidates)
        {
            var s1 = t1.Schedules.First(s => s.StationId == sourceStationId);

            foreach (var hubSchedule in t1.Schedules.Where(s => s.Sequence > s1.Sequence && s.StationId != destinationStationId))
            {
                var leg1 = BuildSegmentResult(t1, sourceStationId, hubSchedule.StationId, seatCount);
                if (leg1 is null) continue;

                foreach (var t2 in secondLegCandidates)
                {
                    if (t2.Id == t1.Id) continue;

                    var leg2 = BuildSegmentResult(t2, hubSchedule.StationId, destinationStationId, seatCount);
                    if (leg2 is null) continue;

                    var layover = (leg2.DepartureTime - leg1.ArrivalTime).TotalMinutes;
                    if (layover < minLayover || layover > maxLayover)
                        continue;

                    if (!seenPairs.Add((t1.Id, t2.Id, hubSchedule.StationId)))
                        continue;

                    transfers.Add(new TransferJourneyResultDto(
                        leg1,
                        leg2,
                        hubSchedule.StationId,
                        hubSchedule.Station.Name,
                        hubSchedule.Station.Code,
                        Math.Round(layover, 0),
                        Math.Round((leg2.ArrivalTime - leg1.DepartureTime).TotalMinutes, 0),
                        leg1.JourneyDistanceKm + leg2.JourneyDistanceKm,
                        leg1.TicketPrice + leg2.TicketPrice,
                        Math.Min(leg1.AvailableSeats, leg2.AvailableSeats)));
                }
            }
        }

        return transfers;
    }

    private TripSearchResultDto? BuildSegmentResult(TrainTrip trip, int sourceStationId, int destinationStationId, int seatCount)
    {
        var srcSchedule = trip.Schedules.FirstOrDefault(s => s.StationId == sourceStationId);
        var dstSchedule = trip.Schedules.FirstOrDefault(s => s.StationId == destinationStationId);
        if (srcSchedule is null || dstSchedule is null || !srcSchedule.DepartureDateTime.HasValue)
            return null;

        // Enforce correct route direction
        if (srcSchedule.Sequence >= dstSchedule.Sequence)
            return null;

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
            return null;

        var journeyDistance = dstSchedule.CumulativeDistanceKm - srcSchedule.CumulativeDistanceKm;
        var price = PricingRules.CalculateTicketPrice(journeyDistance, _settings.PricePerKm);
        var departureTime = srcSchedule.DepartureDateTime.Value;
        var arrivalTime = dstSchedule.ArrivalDateTime;

        return new TripSearchResultDto(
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
            trip.Status);
    }
}
