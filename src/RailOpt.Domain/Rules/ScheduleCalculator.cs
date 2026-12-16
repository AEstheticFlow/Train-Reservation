using RailOpt.Domain.Entities;

namespace RailOpt.Domain.Rules;

public static class ScheduleCalculator
{
    public static List<TripSchedule> CalculateSchedules(
        int trainTripId,
        DateTime tripDepartureDateTime,
        decimal baseSpeedKmh,
        IReadOnlyCollection<RouteStation> routeStations)
    {
        if (baseSpeedKmh <= 0)
            throw new DomainException("Base speed (km/h) must be positive.");

        RouteRules.ValidateRouteStations(routeStations);

        var ordered = routeStations.OrderBy(rs => rs.Sequence).ToList();
        var schedules = new List<TripSchedule>(ordered.Count);

        var currentTime = tripDepartureDateTime;
        decimal cumulativeDistance = 0;

        for (var i = 0; i < ordered.Count; i++)
        {
            var rs = ordered[i];
            if (i == 0)
            {
                schedules.Add(new TripSchedule
                {
                    TrainTripId = trainTripId,
                    StationId = rs.StationId,
                    Sequence = rs.Sequence,
                    ArrivalDateTime = currentTime,
                    DepartureDateTime = currentTime,
                    StopDurationMinutes = 0,
                    CumulativeDistanceKm = 0
                });
            }
            else
            {
                var travelMinutes = (double)(rs.DistanceFromPreviousKm / baseSpeedKmh) * 60.0;
                var arrival = currentTime.AddMinutes(travelMinutes);
                cumulativeDistance += rs.DistanceFromPreviousKm;

                var isLast = i == ordered.Count - 1;
                DateTime? departure = isLast ? null : arrival.AddMinutes(rs.StopDurationMinutes);

                schedules.Add(new TripSchedule
                {
                    TrainTripId = trainTripId,
                    StationId = rs.StationId,
                    Sequence = rs.Sequence,
                    ArrivalDateTime = arrival,
                    DepartureDateTime = departure,
                    StopDurationMinutes = isLast ? 0 : rs.StopDurationMinutes,
                    CumulativeDistanceKm = cumulativeDistance
                });

                if (departure.HasValue)
                {
                    currentTime = departure.Value;
                }
            }
        }

        return schedules;
    }
}
