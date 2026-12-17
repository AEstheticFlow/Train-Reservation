using RailOpt.Domain.Enums;

namespace RailOpt.Application.DTOs;

public enum SortCriterion
{
    EarliestDeparture = 1,
    EarliestArrival = 2,
    ShortestDuration = 3,
    LowestPrice = 4,
    MostAvailableSeats = 5
}

public record TripSearchResultDto(
    int TrainTripId,
    string TrainNumber,
    string TrainName,
    string RouteCode,
    string RouteName,
    int SourceStationId,
    string SourceStationName,
    int DestinationStationId,
    string DestinationStationName,
    int SourceSequence,
    int DestinationSequence,
    DateTime DepartureTime,
    DateTime ArrivalTime,
    double DurationMinutes,
    decimal JourneyDistanceKm,
    decimal TicketPrice,
    int AvailableSeats,
    TripStatus Status);

public record SeatLayoutItemDto(
    int SeatId,
    int CarriageNumber,
    int SeatNumber,
    int RowNumber,
    int ColumnNumber,
    SeatType SeatType,
    bool IsAvailable,
    bool IsProposed);

public record ProposedAllocationDto(
    TripSearchResultDto Trip,
    int RequestedSeats,
    List<SeatLayoutItemDto> SelectedSeats,
    List<SeatLayoutItemDto> AllSeatsLayout,
    decimal TotalPrice);

public record PaymentRequestDto(
    PaymentMethod Method,
    string? CardHolderName,
    string? CardNumber,
    string? Expiry,
    string? Cvv,
    string? WalletPhone);

public record TransferJourneyResultDto(
    TripSearchResultDto Leg1,
    TripSearchResultDto Leg2,
    int TransferStationId,
    string TransferStationName,
    string TransferStationCode,
    double LayoverMinutes,
    double TotalDurationMinutes,
    decimal TotalDistanceKm,
    decimal TotalPrice,
    int MinAvailableSeats);

public record ProposedTransferAllocationDto(
    ProposedAllocationDto Leg1,
    ProposedAllocationDto Leg2,
    string TransferStationName,
    double LayoverMinutes,
    decimal CombinedTotalPrice);

public record TicketVerificationResultDto(
    bool IsFound,
    bool IsValidForBoarding,
    string StatusBadge,
    string Message,
    string? TicketNumber,
    string? ValidationToken,
    string? BookingReference,
    string? PassengerName,
    string? TrainLabel,
    string? RouteLabel,
    string? SeatLabel,
    DateTime? DepartureTime,
    DateTime? ArrivalTime,
    decimal? Price,
    TicketStatus? TicketStatus);
