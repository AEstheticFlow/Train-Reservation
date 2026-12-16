namespace RailOpt.Domain.Entities;

public class Route
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<RouteStation> RouteStations { get; set; } = new List<RouteStation>();
    public ICollection<TrainTrip> TrainTrips { get; set; } = new List<TrainTrip>();

    public decimal GetTotalDistanceKm() =>
        RouteStations.Sum(rs => rs.DistanceFromPreviousKm);
}
