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
