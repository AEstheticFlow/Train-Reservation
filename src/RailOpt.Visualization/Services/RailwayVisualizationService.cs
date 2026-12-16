using Microsoft.EntityFrameworkCore;
using RailOpt.Application.Interfaces;
using RailOpt.Domain.Enums;
using RailOpt.Domain.Rules;
using RailOpt.Visualization.DTOs;

namespace RailOpt.Visualization.Services;

public class RailwayVisualizationService
{
    private readonly IRailOptDbContext _db;

    public RailwayVisualizationService(IRailOptDbContext db) => _db = db;

    public async Task<NetworkGraphDto> GetNetworkGraphAsync(CancellationToken ct = default)
    {
        var stations = await _db.Stations.Where(s => s.IsActive).ToListAsync(ct);
        var routes = await _db.Routes
            .Include(r => r.RouteStations.OrderBy(rs => rs.Sequence))
            .ThenInclude(rs => rs.Station)
            .Where(r => r.IsActive)
            .ToListAsync(ct);

        var nodes = stations.Select(s => new NetworkNodeDto($"S{s.Id}", s.Code, s.Name, s.City)).ToList();
        var edges = new List<NetworkEdgeDto>();

        foreach (var route in routes)
        {
            var ordered = route.RouteStations.OrderBy(rs => rs.Sequence).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                var prev = ordered[i - 1];
                var curr = ordered[i];
                edges.Add(new NetworkEdgeDto(
                    $"E_{route.Id}_{i}",
                    $"S{prev.StationId}",
                    $"S{curr.StationId}",
                    route.Code,
                    curr.DistanceFromPreviousKm));
            }
        }

        return new NetworkGraphDto(nodes, edges);
    }

    public async Task<TripSimulationDto?> GetTripSimulationAsync(int trainTripId, CancellationToken ct = default)
    {
        var trip = await _db.TrainTrips
            .Include(t => t.Train)
            .Include(t => t.Route)
            .Include(t => t.Schedules.OrderBy(s => s.Sequence))
            .ThenInclude(s => s.Station)
            .FirstOrDefaultAsync(t => t.Id == trainTripId, ct);

        if (trip is null) return null;

        var stops = trip.Schedules.OrderBy(s => s.Sequence).Select(s => new SimulationStopDto(
            s.Sequence,
            s.Station.Code,
            s.Station.Name,
            s.ArrivalDateTime,
            s.DepartureDateTime,
            s.StopDurationMinutes,
            s.CumulativeDistanceKm)).ToList();

        return new TripSimulationDto(
            trip.Id,
            trip.Train.TrainNumber,
            trip.Route.Name,
            stops.LastOrDefault()?.CumulativeDistanceKm ?? 0m,
            stops);
    }

    public async Task<List<OccupancySeatDto>> GetSeatOccupancyAsync(int trainTripId, int startSeq, int endSeq, CancellationToken ct = default)
    {
        var trip = await _db.TrainTrips
            .Include(t => t.Train).ThenInclude(tr => tr.Carriages).ThenInclude(c => c.Seats)
            .Include(t => t.SeatReservations.Where(r => r.Status == ReservationStatus.Active))
            .FirstOrDefaultAsync(t => t.Id == trainTripId, ct);

        if (trip is null) return new List<OccupancySeatDto>();

        var reservedSeatIds = trip.SeatReservations
            .Where(r => SegmentOverlapRules.IntervalsOverlap(r.StartSequence, r.EndSequence, startSeq, endSeq))
            .Select(r => r.SeatId)
            .ToHashSet();

        return trip.Train.Carriages
            .OrderBy(c => c.CarriageNumber)
            .SelectMany(c => c.Seats.OrderBy(s => s.SeatNumber).Select(s => new OccupancySeatDto(
                s.SeatNumber,
                c.CarriageNumber,
                s.RowNumber,
                s.ColumnNumber,
                reservedSeatIds.Contains(s.Id) ? "Reserved" : "Available")))
            .ToList();
    }
}
