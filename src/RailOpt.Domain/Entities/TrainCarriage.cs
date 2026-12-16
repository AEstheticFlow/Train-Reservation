namespace RailOpt.Domain.Entities;

public class TrainCarriage
{
    public int Id { get; set; }
    public int TrainId { get; set; }
    public int CarriageNumber { get; set; }
    public int Capacity { get; set; }

    public Train Train { get; set; } = null!;
    public ICollection<Seat> Seats { get; set; } = new List<Seat>();
}
