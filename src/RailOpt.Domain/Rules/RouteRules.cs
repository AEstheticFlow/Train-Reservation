using RailOpt.Domain.Entities;

namespace RailOpt.Domain.Rules;

public static class RouteRules
{
    public static void ValidateRouteStations(IReadOnlyCollection<RouteStation> routeStations)
    {
        if (routeStations is null || routeStations.Count < 2)
        {
            throw new DomainException("A route must contain at least two stations.");
        }

        var ordered = routeStations.OrderBy(rs => rs.Sequence).ToList();

        var distinctStationIds = new HashSet<int>();
        for (var i = 0; i < ordered.Count; i++)
        {
            var current = ordered[i];
            var expectedSequence = i + 1;

            if (current.Sequence != expectedSequence)
            {
                throw new DomainException($"Route station sequence must be contiguous starting at 1. Expected {expectedSequence}, found {current.Sequence}.");
            }

            if (!distinctStationIds.Add(current.StationId))
            {
                throw new DomainException($"Station ID {current.StationId} appears more than once in the route.");
            }

            if (i == 0)
            {
                if (current.DistanceFromPreviousKm != 0)
                {
                    throw new DomainException("The first station in a route must have DistanceFromPreviousKm equal to 0.");
                }
            }
            else
            {
                if (current.DistanceFromPreviousKm <= 0)
                {
                    throw new DomainException($"Station at sequence {current.Sequence} must have a positive DistanceFromPreviousKm.");
                }
            }

            if (current.StopDurationMinutes < 0)
            {
                throw new DomainException($"StopDurationMinutes cannot be negative (sequence {current.Sequence}).");
            }
        }
    }
}
