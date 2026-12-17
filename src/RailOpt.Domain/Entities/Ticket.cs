using RailOpt.Domain.Enums;

namespace RailOpt.Domain.Entities;

public class Ticket
{
    public int Id { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string ValidationToken { get; set; } = string.Empty;
    public int BookingId { get; set; }
    public string CustomerId { get; set; } = string.Empty;
    public int TrainTripId { get; set; }
    public int SeatReservationId { get; set; }
    public int SeatId { get; set; }
    public int SourceStationId { get; set; }
    public int DestinationStationId { get; set; }
    public decimal Price { get; set; }
    public TicketStatus Status { get; set; } = TicketStatus.Active;
    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CancelledAt { get; set; }

    public Booking Booking { get; set; } = null!;
    public TrainTrip TrainTrip { get; set; } = null!;
    public SeatReservation SeatReservation { get; set; } = null!;
    public Seat Seat { get; set; } = null!;
    public Station SourceStation { get; set; } = null!;
    public Station DestinationStation { get; set; } = null!;
}
