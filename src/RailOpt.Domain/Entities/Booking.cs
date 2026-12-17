using RailOpt.Domain.Enums;

namespace RailOpt.Domain.Entities;

public class Booking
{
    public int Id { get; set; }
    public string BookingReference { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string CustomerNameSnapshot { get; set; } = string.Empty;
    public string CustomerEmailSnapshot { get; set; } = string.Empty;
    public string CustomerPhoneSnapshot { get; set; } = string.Empty;
    public int TrainTripId { get; set; }
    public int SourceStationId { get; set; }
    public int DestinationStationId { get; set; }
    public int SourceSequence { get; set; }
    public int DestinationSequence { get; set; }
    public int NumberOfSeats { get; set; }
    public decimal TotalPrice { get; set; }
    public BookingStatus Status { get; set; } = BookingStatus.Confirmed;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CancelledAt { get; set; }

    public TrainTrip TrainTrip { get; set; } = null!;
    public Station SourceStation { get; set; } = null!;
    public Station DestinationStation { get; set; } = null!;
    public ICollection<SeatReservation> SeatReservations { get; set; } = new List<SeatReservation>();
    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
    public ICollection<PaymentTransaction> PaymentTransactions { get; set; } = new List<PaymentTransaction>();
}
