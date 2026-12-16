using RailOpt.Domain.Enums;

namespace RailOpt.Domain.Entities;

public class Seat
{
    public int Id { get; set; }
    public int CarriageId { get; set; }
    public int SeatNumber { get; set; }
    public int RowNumber { get; set; }
    public int ColumnNumber { get; set; }
    public SeatType SeatType { get; set; } = SeatType.Standard;
    public bool IsActive { get; set; } = true;

    public TrainCarriage Carriage { get; set; } = null!;
    public ICollection<SeatReservation> SeatReservations { get; set; } = new List<SeatReservation>();
}
