using RailOpt.Domain.Enums;

namespace RailOpt.Domain.Entities;

public class PaymentTransaction
{
    public int Id { get; set; }
    public string TransactionReference { get; set; } = string.Empty;
    public int BookingId { get; set; }
    public string CustomerId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EGP";
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.SimulatedStripe;
    public string? CardLast4 { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Succeeded;
    public PaymentTransactionType TransactionType { get; set; } = PaymentTransactionType.Charge;
    public string ProviderReference { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Booking Booking { get; set; } = null!;
}
