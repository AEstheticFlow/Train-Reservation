namespace RailOpt.Application.DTOs;

public record BulkImportResultDto(
    int TripsImported,
    int SchedulesImported,
    int SkippedRows,
    double ElapsedSeconds,
    string SourceName);

public record PagedResultDto<T>(
    List<T> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling((double)TotalCount / PageSize));
}
