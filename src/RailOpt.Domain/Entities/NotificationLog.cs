using RailOpt.Domain.Enums;

namespace RailOpt.Domain.Entities;

public class NotificationLog
{
    public int Id { get; set; }
    public int? BookingId { get; set; }
    public string CustomerId { get; set; } = string.Empty;
    public string Recipient { get; set; } = string.Empty;
    public NotificationChannel Channel { get; set; }
    public NotificationEventType EventType { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public NotificationStatus Status { get; set; } = NotificationStatus.Logged;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Booking? Booking { get; set; }
}
