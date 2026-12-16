namespace RailOpt.Application.DTOs;

public record StationDto(int Id, string Name, string Code, string City, bool IsActive);

public record RouteStationInputDto(int StationId, int Sequence, decimal DistanceFromPreviousKm, int StopDurationMinutes);

public record RouteSummaryDto(int Id, string Name, string Code, string? Description, bool IsActive, int StationCount, decimal TotalDistanceKm);

public record TrainSummaryDto(int Id, string TrainNumber, string Name, string? Description, bool IsActive, int CarriageCount, int TotalSeats);

public record TripSummaryDto(
    int Id,
    string TrainNumber,
    string TrainName,
    string RouteName,
    string RouteCode,
    DateTime DepartureDateTime,
    decimal BaseSpeedKmh,
    string Status,
    int ConfirmedBookingCount);
