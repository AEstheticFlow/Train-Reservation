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
