using RailOpt.Domain.Enums;

namespace RailOpt.Domain.Entities;

public class SeatReservation
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public int TrainTripId { get; set; }
    public int SeatId { get; set; }
    public int StartSequence { get; set; }
    public int EndSequence { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Active;

    public Booking Booking { get; set; } = null!;
    public TrainTrip TrainTrip { get; set; } = null!;
    public Seat Seat { get; set; } = null!;
    public Ticket? Ticket { get; set; }
}
