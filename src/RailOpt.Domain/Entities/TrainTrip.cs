using RailOpt.Domain.Enums;

namespace RailOpt.Domain.Entities;

public class TrainTrip
{
    public int Id { get; set; }
    public int TrainId { get; set; }
    public int RouteId { get; set; }
    public DateTime DepartureDateTime { get; set; }
    public decimal BaseSpeedKmh { get; set; }
    public TripStatus Status { get; set; } = TripStatus.Scheduled;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Train Train { get; set; } = null!;
    public Route Route { get; set; } = null!;
    public ICollection<TripSchedule> Schedules { get; set; } = new List<TripSchedule>();
    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
    public ICollection<SeatReservation> SeatReservations { get; set; } = new List<SeatReservation>();
}
