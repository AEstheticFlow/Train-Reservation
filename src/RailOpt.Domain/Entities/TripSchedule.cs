namespace RailOpt.Domain.Entities;

public class TripSchedule
{
    public int Id { get; set; }
    public int TrainTripId { get; set; }
    public int StationId { get; set; }
    public int Sequence { get; set; }
    public DateTime ArrivalDateTime { get; set; }
    public DateTime? DepartureDateTime { get; set; }
    public int StopDurationMinutes { get; set; }
    public decimal CumulativeDistanceKm { get; set; }

    public TrainTrip TrainTrip { get; set; } = null!;
    public Station Station { get; set; } = null!;
}
