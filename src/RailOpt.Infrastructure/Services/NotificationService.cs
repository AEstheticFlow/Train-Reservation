using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RailOpt.Application.Interfaces;
using RailOpt.Application.Options;
using RailOpt.Domain.Entities;
using RailOpt.Domain.Enums;
using RailOpt.Infrastructure.Data;

namespace RailOpt.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly RailOptDbContext _db;
    private readonly SmtpSettings _smtp;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        RailOptDbContext db,
        IOptions<SmtpSettings> smtp,
        ILogger<NotificationService> logger)
    {
        _db = db;
        _smtp = smtp.Value;
        _logger = logger;
    }

    public async Task NotifyBookingEventAsync(
        int? bookingId,
        string customerId,
        string email,
        string phone,
        NotificationEventType eventType,
        string subject,
        string message,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(email))
        {
            var emailStatus = NotificationStatus.Logged;
            if (!string.IsNullOrWhiteSpace(_smtp.Host))
            {
                try
                {
                    using var client = new SmtpClient(_smtp.Host, _smtp.Port)
                    {
                        EnableSsl = _smtp.EnableSsl,
                        Timeout = 5000
                    };
                    if (!string.IsNullOrWhiteSpace(_smtp.Username))
                    {
                        client.Credentials = new NetworkCredential(_smtp.Username, _smtp.Password);
                    }
                    using var mail = new MailMessage(_smtp.FromEmail, email, subject, message);
                    await client.SendMailAsync(mail, ct);
                    emailStatus = NotificationStatus.Sent;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "SMTP dispatch failed for {Email}; persisted notification to audit log.", email);
                    emailStatus = NotificationStatus.Logged;
                }
            }

            _db.NotificationLogs.Add(new NotificationLog
            {
                BookingId = bookingId,
                CustomerId = customerId,
                Recipient = email,
                Channel = NotificationChannel.Email,
                EventType = eventType,
                Subject = subject,
                Message = message,
                Status = emailStatus,
                CreatedAt = now
            });
        }

        if (!string.IsNullOrWhiteSpace(phone))
        {
            _db.NotificationLogs.Add(new NotificationLog
            {
                BookingId = bookingId,
                CustomerId = customerId,
                Recipient = phone,
                Channel = NotificationChannel.Sms,
                EventType = eventType,
                Subject = subject,
                Message = message,
                Status = NotificationStatus.Logged,
                CreatedAt = now
            });
        }

        await _db.SaveChangesAsync(ct);
    }
}
