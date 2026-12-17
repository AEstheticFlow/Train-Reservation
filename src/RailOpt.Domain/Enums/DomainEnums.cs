namespace RailOpt.Domain.Enums;

public enum TripStatus
{
    Scheduled = 1,
    Delayed = 2,
    Departed = 3,
    Completed = 4,
    Cancelled = 5
}

public enum BookingStatus
{
    Confirmed = 1,
    Cancelled = 2
}

public enum ReservationStatus
{
    Active = 1,
    Released = 2
}

public enum TicketStatus
{
    Active = 1,
    Cancelled = 2
}

public enum SeatType
{
    Standard = 1,
    Window = 2,
    Aisle = 3
}

public enum PaymentMethod
{
    CreditCard = 1,
    DebitCard = 2,
    MobileWallet = 3,
    SimulatedStripe = 4
}

public enum PaymentStatus
{
    Succeeded = 1,
    Refunded = 2,
    Failed = 3
}

public enum PaymentTransactionType
{
    Charge = 1,
    AdditionalCharge = 2,
    PartialRefund = 3,
    FullRefund = 4
}

public enum NotificationChannel
{
    Email = 1,
    Sms = 2
}

public enum NotificationStatus
{
    Sent = 1,
    Logged = 2,
    Failed = 3
}

public enum NotificationEventType
{
    BookingConfirmed = 1,
    BookingModified = 2,
    TicketCancelled = 3,
    BookingCancelled = 4,
    PaymentReceipt = 5,
    RefundIssued = 6
}
