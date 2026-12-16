namespace RailOpt.Application.Options;

public class RailOptSettings
{
    public const string SectionName = "RailOpt";
    public int DefaultCarriageCapacity { get; set; } = 60;
    public decimal PricePerKm { get; set; } = 0.50m;
}
