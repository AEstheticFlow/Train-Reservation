namespace RailOpt.Domain.Entities;

public class Train
{
    public int Id { get; set; }
    public string TrainNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<TrainCarriage> Carriages { get; set; } = new List<TrainCarriage>();
    public ICollection<TrainTrip> TrainTrips { get; set; } = new List<TrainTrip>();
}
