namespace RailOpt.Visualization.DTOs;

public record NetworkNodeDto(string Id, string Code, string Name, string City);
public record NetworkEdgeDto(string Id, string Source, string Target, string RouteCode, decimal DistanceKm);
public record NetworkGraphDto(List<NetworkNodeDto> Nodes, List<NetworkEdgeDto> Edges);

public record SimulationStopDto(
    int Sequence,
    string StationCode,
    string StationName,
    DateTime ArrivalTime,
    DateTime? DepartureTime,
    int StopMinutes,
    decimal CumulativeDistanceKm);

public record TripSimulationDto(
    int TrainTripId,
    string TrainNumber,
    string RouteName,
    decimal TotalDistanceKm,
    List<SimulationStopDto> Stops);

public record OccupancySeatDto(int SeatNumber, int CarriageNumber, int RowNumber, int ColumnNumber, string State);
