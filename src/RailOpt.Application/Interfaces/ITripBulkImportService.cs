using RailOpt.Application.DTOs;

namespace RailOpt.Application.Interfaces;

public interface ITripBulkImportService
{
    Task<BulkImportResultDto> ImportTripsFromCsvAsync(Stream csvStream, string sourceName, CancellationToken ct = default);
    Task<BulkImportResultDto> ImportTripsFromFileAsync(string filePath, CancellationToken ct = default);
    Task<int> ClearUnbookedTripsBatchedAsync(int keepRecentCount = 20, CancellationToken ct = default);
}
