using RailOpt.Domain.Enums;

namespace RailOpt.Application.Interfaces;

public interface INotificationService
{
    Task NotifyBookingEventAsync(
        int? bookingId,
        string customerId,
        string email,
        string phone,
        NotificationEventType eventType,
        string subject,
        string message,
        CancellationToken ct = default);
}
