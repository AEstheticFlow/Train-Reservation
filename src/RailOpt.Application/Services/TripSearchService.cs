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
    private const int MaxTransferResults = 50;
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

        var seatCountsByTrain = await GetActiveSeatCountsByTrainAsync(ct);

        // Indexed lookup on TripSchedules(StationId, DepartureDateTime)
        var candidateIdsQuery = _db.TripSchedules
            .AsNoTracking()
            .Where(s => s.StationId == sourceStationId &&
                        s.DepartureDateTime.HasValue &&
                        s.DepartureDateTime.Value >= targetDate &&
                        s.DepartureDateTime.Value < nextDate)
            .Select(s => s.TrainTripId)
            .Distinct();

        var trips = await _db.TrainTrips
            .AsNoTracking()
            .Include(t => t.Train)
            .Include(t => t.Route)
            .Include(t => t.Schedules).ThenInclude(s => s.Station)
            .Include(t => t.SeatReservations.Where(r => r.Status == ReservationStatus.Active))
            .Where(t => t.Status != TripStatus.Cancelled && t.Status != TripStatus.Completed)
            .Where(t => candidateIdsQuery.Contains(t.Id))
            .Where(t => t.Schedules.Any(s => s.StationId == destinationStationId))
            .ToListAsync(ct);

        var results = new List<TripSearchResultDto>(trips.Count);

        foreach (var trip in trips)
        {
            var totalActiveSeats = seatCountsByTrain.GetValueOrDefault(trip.TrainId, 0);
            var dto = BuildSegmentResult(trip, sourceStationId, destinationStationId, seatCount, totalActiveSeats);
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
        var nextDate = targetDate.AddDays(1);
        var seatCountsByTrain = await GetActiveSeatCountsByTrainAsync(ct);

        // 1. Indexed lookup for Leg 1 trips departing sourceStationId on travelDate
        var leg1IdsQuery = _db.TripSchedules
            .AsNoTracking()
            .Where(s => s.StationId == sourceStationId &&
                        s.DepartureDateTime.HasValue &&
                        s.DepartureDateTime.Value >= targetDate &&
                        s.DepartureDateTime.Value < nextDate)
            .Select(s => s.TrainTripId)
            .Distinct();

        var firstLegCandidates = await _db.TrainTrips
            .AsNoTracking()
            .Include(t => t.Train)
            .Include(t => t.Route)
            .Include(t => t.Schedules).ThenInclude(s => s.Station)
            .Include(t => t.SeatReservations.Where(r => r.Status == ReservationStatus.Active))
            .Where(t => t.Status != TripStatus.Cancelled && t.Status != TripStatus.Completed)
            .Where(t => leg1IdsQuery.Contains(t.Id))
            .ToListAsync(ct);

        var leg1Options = new List<(TripSearchResultDto Leg1, int HubId, string HubCode)>();
        foreach (var t1 in firstLegCandidates)
        {
            var s1 = t1.Schedules.FirstOrDefault(s => s.StationId == sourceStationId);
            if (s1 is null) continue;
            var totalSeats1 = seatCountsByTrain.GetValueOrDefault(t1.TrainId, 0);

            foreach (var hubSchedule in t1.Schedules.Where(s => s.Sequence > s1.Sequence && s.StationId != destinationStationId))
            {
                var leg1 = BuildSegmentResult(t1, sourceStationId, hubSchedule.StationId, seatCount, totalSeats1);
                if (leg1 is not null)
                    leg1Options.Add((leg1, hubSchedule.StationId, hubSchedule.Station.Code));
            }
        }

        if (leg1Options.Count == 0)
            return new List<TransferJourneyResultDto>();

        var minLayover = _settings.MinTransferLayoverMinutes;
        var maxLayover = _settings.MaxTransferLayoverMinutes;
        var hubIds = leg1Options.Select(x => x.HubId).Distinct().ToList();
        var minLeg2Dep = leg1Options.Min(x => x.Leg1.ArrivalTime).AddMinutes(minLayover);
        var maxLeg2Dep = leg1Options.Max(x => x.Leg1.ArrivalTime).AddMinutes(maxLayover);

        // 2. Indexed lookup for Leg 2 trips departing candidate hubs in the exact transfer time window
        var leg2IdsQuery = _db.TripSchedules
            .AsNoTracking()
            .Where(s => hubIds.Contains(s.StationId) &&
                        s.DepartureDateTime.HasValue &&
                        s.DepartureDateTime.Value >= minLeg2Dep &&
                        s.DepartureDateTime.Value <= maxLeg2Dep)
            .Select(s => s.TrainTripId)
            .Distinct();

        var secondLegCandidates = await _db.TrainTrips
            .AsNoTracking()
            .Include(t => t.Train)
            .Include(t => t.Route)
            .Include(t => t.Schedules).ThenInclude(s => s.Station)
            .Include(t => t.SeatReservations.Where(r => r.Status == ReservationStatus.Active))
            .Where(t => t.Status != TripStatus.Cancelled && t.Status != TripStatus.Completed)
            .Where(t => leg2IdsQuery.Contains(t.Id))
            .Where(t => t.Schedules.Any(s => s.StationId == destinationStationId))
            .ToListAsync(ct);

        var transfers = new List<TransferJourneyResultDto>();
        var seenPairs = new HashSet<(int Leg1TripId, int Leg2TripId, int HubId)>();

        foreach (var opt in leg1Options)
        {
            foreach (var t2 in secondLegCandidates)
            {
                if (t2.Id == opt.Leg1.TrainTripId) continue;

                var totalSeats2 = seatCountsByTrain.GetValueOrDefault(t2.TrainId, 0);
                var leg2 = BuildSegmentResult(t2, opt.HubId, destinationStationId, seatCount, totalSeats2);
                if (leg2 is null) continue;

                var layover = (leg2.DepartureTime - opt.Leg1.ArrivalTime).TotalMinutes;
                if (layover < minLayover || layover > maxLayover)
                    continue;

                if (!seenPairs.Add((opt.Leg1.TrainTripId, t2.Id, opt.HubId)))
                    continue;

                transfers.Add(new TransferJourneyResultDto(
                    opt.Leg1,
                    leg2,
                    opt.HubId,
                    opt.Leg1.DestinationStationName,
                    opt.HubCode,
                    Math.Round(layover, 0),
                    Math.Round((leg2.ArrivalTime - opt.Leg1.DepartureTime).TotalMinutes, 0),
                    opt.Leg1.JourneyDistanceKm + leg2.JourneyDistanceKm,
                    opt.Leg1.TicketPrice + leg2.TicketPrice,
                    Math.Min(opt.Leg1.AvailableSeats, leg2.AvailableSeats)));
            }
        }

        if (transfers.Count > MaxTransferResults)
        {
            transfers = transfers
                .OrderBy(t => t.TotalDurationMinutes)
                .ThenBy(t => t.TotalPrice)
                .Take(MaxTransferResults)
                .ToList();
        }

        return transfers;
    }

    private async Task<Dictionary<int, int>> GetActiveSeatCountsByTrainAsync(CancellationToken ct)
    {
        return await _db.Seats
            .AsNoTracking()
            .Where(s => s.IsActive)
            .GroupBy(s => s.Carriage.TrainId)
            .Select(g => new { TrainId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TrainId, x => x.Count, ct);
    }

    private TripSearchResultDto? BuildSegmentResult(
        TrainTrip trip,
        int sourceStationId,
        int destinationStationId,
        int seatCount,
        int totalActiveSeats)
    {
        var srcSchedule = trip.Schedules.FirstOrDefault(s => s.StationId == sourceStationId);
        var dstSchedule = trip.Schedules.FirstOrDefault(s => s.StationId == destinationStationId);
        if (srcSchedule is null || dstSchedule is null || !srcSchedule.DepartureDateTime.HasValue)
            return null;

        // Enforce correct route direction
        if (srcSchedule.Sequence >= dstSchedule.Sequence)
            return null;

        var unavailableCount = trip.SeatReservations
            .Where(r => r.Status == ReservationStatus.Active &&
                        SegmentOverlapRules.IntervalsOverlap(r.StartSequence, r.EndSequence, srcSchedule.Sequence, dstSchedule.Sequence))
            .Select(r => r.SeatId)
            .Distinct()
            .Count();

        var availableCount = Math.Max(0, totalActiveSeats - unavailableCount);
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
