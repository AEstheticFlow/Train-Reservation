namespace RailOpt.Domain.Entities;

public class RouteStation
{
    public int Id { get; set; }
    public int RouteId { get; set; }
    public int StationId { get; set; }
    public int Sequence { get; set; }
    public decimal DistanceFromPreviousKm { get; set; }
    public int StopDurationMinutes { get; set; }

    public Route Route { get; set; } = null!;
    public Station Station { get; set; } = null!;
}
