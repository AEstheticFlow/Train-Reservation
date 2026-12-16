namespace RailOpt.Domain.Entities;

public class Station
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public ICollection<RouteStation> RouteStations { get; set; } = new List<RouteStation>();
}
