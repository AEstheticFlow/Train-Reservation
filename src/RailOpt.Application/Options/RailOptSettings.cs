namespace RailOpt.Application.Options;

public class RailOptSettings
{
    public const string SectionName = "RailOpt";
    public int DefaultCarriageCapacity { get; set; } = 60;
    public decimal PricePerKm { get; set; } = 0.50m;
    public int MinTransferLayoverMinutes { get; set; } = 20;
    public int MaxTransferLayoverMinutes { get; set; } = 240;
}

public class SmtpSettings
{
    public const string SectionName = "Smtp";
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FromEmail { get; set; } = "noreply@railopt.local";
    public bool EnableSsl { get; set; } = true;
}
