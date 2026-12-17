using System.Data;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RailOpt.Application.DTOs;
using RailOpt.Application.Interfaces;
using RailOpt.Domain.Enums;
using RailOpt.Domain.Rules;
using RailOpt.Infrastructure.Data;

namespace RailOpt.Infrastructure.Services;

public class TripCsvBulkImportService : ITripBulkImportService
{
    private const int ChunkSize = 10_000;
    private const int BulkTimeoutSeconds = 300;
    private readonly RailOptDbContext _db;

    public TripCsvBulkImportService(RailOptDbContext db)
    {
        _db = db;
    }

    public async Task<BulkImportResultDto> ImportTripsFromFileAsync(string filePath, CancellationToken ct = default)
    {
        if (!File.Exists(filePath))
            throw new DomainException($"CSV file not found: {filePath}");

        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 65536, useAsync: true);
        return await ImportTripsFromCsvAsync(stream, Path.GetFileName(filePath), ct);
    }

    public async Task<BulkImportResultDto> ImportTripsFromCsvAsync(Stream csvStream, string sourceName, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        var trainMap = await _db.Trains
            .AsNoTracking()
            .ToDictionaryAsync(t => t.TrainNumber, t => t.Id, StringComparer.OrdinalIgnoreCase, ct);

        var routes = await _db.Routes
            .AsNoTracking()
            .Include(r => r.RouteStations.OrderBy(rs => rs.Sequence))
            .ToListAsync(ct);

        var routeMap = routes.ToDictionary(
            r => r.Code,
            r => (r.Id, Stations: r.RouteStations.OrderBy(rs => rs.Sequence).ToList()),
            StringComparer.OrdinalIgnoreCase);

        if (trainMap.Count == 0 || routeMap.Count == 0)
            throw new DomainException("Trains and Routes must be seeded before bulk importing trips.");

        var connString = _db.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Database connection string is not configured.");

        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        // Lock TrainTrips exclusively so we can assign contiguous Ids with KeepIdentity safely
        int nextTripId;
        await using (var maxCmd = new SqlCommand("SELECT ISNULL(MAX(Id), 0) FROM dbo.TrainTrips WITH (TABLOCKX);", conn, tx))
        {
            maxCmd.CommandTimeout = BulkTimeoutSeconds;
            nextTripId = Convert.ToInt32(await maxCmd.ExecuteScalarAsync(ct)) + 1;
        }

        using var tripsTable = CreateTripsTable();
        using var schedulesTable = CreateSchedulesTable();

        var tripsImported = 0;
        var schedulesImported = 0;
        var skippedRows = 0;
        var utcNow = DateTime.UtcNow;

        using var reader = new StreamReader(csvStream, leaveOpen: true);
        string? line;
        var lineNumber = 0;

        while ((line = await reader.ReadLineAsync(ct)) is not null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
                continue;

            // Skip header row
            if (lineNumber == 1 && line.StartsWith("TrainNumber", StringComparison.OrdinalIgnoreCase))
                continue;

            var parts = line.Split(',');
            if (parts.Length < 4)
            {
                skippedRows++;
                continue;
            }

            var trainNumber = parts[0].Trim();
            var routeCode = parts[1].Trim();
            if (!trainMap.TryGetValue(trainNumber, out var trainId) ||
                !routeMap.TryGetValue(routeCode, out var routeInfo))
            {
                skippedRows++;
                continue;
            }

            if (!DateTime.TryParse(parts[2].Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var departureDt) ||
                !decimal.TryParse(parts[3].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var baseSpeedKmh) ||
                baseSpeedKmh <= 0)
            {
                skippedRows++;
                continue;
            }

            var status = TripStatus.Scheduled;
            if (parts.Length >= 5 && Enum.TryParse<TripStatus>(parts[4].Trim(), ignoreCase: true, out var parsedStatus))
            {
                status = parsedStatus;
            }

            var tripId = nextTripId++;
            tripsTable.Rows.Add(tripId, trainId, routeInfo.Id, departureDt, baseSpeedKmh, (int)status, utcNow);
            tripsImported++;

            var schedules = ScheduleCalculator.CalculateSchedules(tripId, departureDt, baseSpeedKmh, routeInfo.Stations);
            foreach (var s in schedules)
            {
                schedulesTable.Rows.Add(
                    s.TrainTripId,
                    s.StationId,
                    s.Sequence,
                    s.ArrivalDateTime,
                    s.DepartureDateTime.HasValue ? s.DepartureDateTime.Value : DBNull.Value,
                    s.StopDurationMinutes,
                    s.CumulativeDistanceKm);
                schedulesImported++;
            }

            if (tripsTable.Rows.Count >= ChunkSize)
            {
                await FlushChunkAsync(conn, tx, tripsTable, schedulesTable, ct);
            }
        }

        if (tripsTable.Rows.Count > 0)
        {
            await FlushChunkAsync(conn, tx, tripsTable, schedulesTable, ct);
        }

        // Reseed TrainTrips identity to the new MAX(Id)
        await using (var reseedCmd = new SqlCommand("DBCC CHECKIDENT ('dbo.TrainTrips', RESEED);", conn, tx))
        {
            reseedCmd.CommandTimeout = BulkTimeoutSeconds;
            await reseedCmd.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
        sw.Stop();

        return new BulkImportResultDto(
            TripsImported: tripsImported,
            SchedulesImported: schedulesImported,
            SkippedRows: skippedRows,
            ElapsedSeconds: Math.Round(sw.Elapsed.TotalSeconds, 2),
            SourceName: sourceName);
    }

    public async Task<int> ClearUnbookedTripsBatchedAsync(int keepRecentCount = 20, CancellationToken ct = default)
    {
        var connString = _db.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Database connection string is not configured.");

        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);

        const string batchDeleteSql = @"
            DELETE TOP (10000) FROM dbo.TrainTrips
            WHERE Id NOT IN (SELECT DISTINCT TrainTripId FROM dbo.Bookings)
              AND Id NOT IN (SELECT DISTINCT TrainTripId FROM dbo.SeatReservations)
              AND Id NOT IN (SELECT DISTINCT TrainTripId FROM dbo.Tickets)
              AND Id NOT IN (SELECT TOP (@Keep) Id FROM dbo.TrainTrips ORDER BY Id ASC);";

        var totalDeleted = 0;
        while (true)
        {
            await using var cmd = new SqlCommand(batchDeleteSql, conn);
            cmd.CommandTimeout = BulkTimeoutSeconds;
            cmd.Parameters.AddWithValue("@Keep", Math.Max(0, keepRecentCount));
            var affected = await cmd.ExecuteNonQueryAsync(ct);
            totalDeleted += affected;
            if (affected < 10_000)
                break;
        }

        return totalDeleted;
    }

    private static async Task FlushChunkAsync(
        SqlConnection conn,
        SqlTransaction tx,
        DataTable tripsTable,
        DataTable schedulesTable,
        CancellationToken ct)
    {
        using (var tripBulk = new SqlBulkCopy(conn, SqlBulkCopyOptions.KeepIdentity | SqlBulkCopyOptions.TableLock, tx))
        {
            tripBulk.DestinationTableName = "dbo.TrainTrips";
            tripBulk.BatchSize = ChunkSize;
            tripBulk.BulkCopyTimeout = BulkTimeoutSeconds;
            tripBulk.ColumnMappings.Add("Id", "Id");
            tripBulk.ColumnMappings.Add("TrainId", "TrainId");
            tripBulk.ColumnMappings.Add("RouteId", "RouteId");
            tripBulk.ColumnMappings.Add("DepartureDateTime", "DepartureDateTime");
            tripBulk.ColumnMappings.Add("BaseSpeedKmh", "BaseSpeedKmh");
            tripBulk.ColumnMappings.Add("Status", "Status");
            tripBulk.ColumnMappings.Add("CreatedAt", "CreatedAt");
            await tripBulk.WriteToServerAsync(tripsTable, ct);
        }

        using (var schedBulk = new SqlBulkCopy(conn, SqlBulkCopyOptions.TableLock, tx))
        {
            schedBulk.DestinationTableName = "dbo.TripSchedules";
            schedBulk.BatchSize = ChunkSize;
            schedBulk.BulkCopyTimeout = BulkTimeoutSeconds;
            schedBulk.ColumnMappings.Add("TrainTripId", "TrainTripId");
            schedBulk.ColumnMappings.Add("StationId", "StationId");
            schedBulk.ColumnMappings.Add("Sequence", "Sequence");
            schedBulk.ColumnMappings.Add("ArrivalDateTime", "ArrivalDateTime");
            schedBulk.ColumnMappings.Add("DepartureDateTime", "DepartureDateTime");
            schedBulk.ColumnMappings.Add("StopDurationMinutes", "StopDurationMinutes");
            schedBulk.ColumnMappings.Add("CumulativeDistanceKm", "CumulativeDistanceKm");
            await schedBulk.WriteToServerAsync(schedulesTable, ct);
        }

        tripsTable.Clear();
        schedulesTable.Clear();
    }

    private static DataTable CreateTripsTable()
    {
        var dt = new DataTable();
        dt.Columns.Add("Id", typeof(int));
        dt.Columns.Add("TrainId", typeof(int));
        dt.Columns.Add("RouteId", typeof(int));
        dt.Columns.Add("DepartureDateTime", typeof(DateTime));
        dt.Columns.Add("BaseSpeedKmh", typeof(decimal));
        dt.Columns.Add("Status", typeof(int));
        dt.Columns.Add("CreatedAt", typeof(DateTime));
        return dt;
    }

    private static DataTable CreateSchedulesTable()
    {
        var dt = new DataTable();
        dt.Columns.Add("TrainTripId", typeof(int));
        dt.Columns.Add("StationId", typeof(int));
        dt.Columns.Add("Sequence", typeof(int));
        dt.Columns.Add("ArrivalDateTime", typeof(DateTime));
        dt.Columns.Add("DepartureDateTime", typeof(DateTime)).AllowDBNull = true;
        dt.Columns.Add("StopDurationMinutes", typeof(int));
        dt.Columns.Add("CumulativeDistanceKm", typeof(decimal));
        return dt;
    }
}
