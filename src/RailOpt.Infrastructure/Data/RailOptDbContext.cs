using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RailOpt.Application.Interfaces;
using RailOpt.Domain.Entities;
using RailOpt.Infrastructure.Identity;

namespace RailOpt.Infrastructure.Data;

public class RailOptDbContext : IdentityDbContext<ApplicationUser>, IRailOptDbContext
{
    public RailOptDbContext(DbContextOptions<RailOptDbContext> options) : base(options) { }

    public DbSet<Station> Stations => Set<Station>();
    public DbSet<Route> Routes => Set<Route>();
    public DbSet<RouteStation> RouteStations => Set<RouteStation>();
    public DbSet<Train> Trains => Set<Train>();
    public DbSet<TrainCarriage> TrainCarriages => Set<TrainCarriage>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<TrainTrip> TrainTrips => Set<TrainTrip>();
    public DbSet<TripSchedule> TripSchedules => Set<TripSchedule>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<SeatReservation> SeatReservations => Set<SeatReservation>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
        => Database.BeginTransactionAsync(cancellationToken);

    public async Task AcquireTripLockAsync(int trainTripId, CancellationToken cancellationToken = default)
    {
        if (!Database.IsSqlServer())
            return;

        var resourceParam = new SqlParameter("@Resource", $"RailOpt_Trip_{trainTripId}");
        var resultParam = new SqlParameter
        {
            ParameterName = "@Result",
            SqlDbType = System.Data.SqlDbType.Int,
            Direction = System.Data.ParameterDirection.Output
        };

        await Database.ExecuteSqlRawAsync(
            "EXEC @Result = sp_getapplock @Resource = @Resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;",
            new[] { resultParam, resourceParam },
            cancellationToken);

        var lockResult = (int)(resultParam.Value ?? -999);
        if (lockResult < 0)
        {
            throw new InvalidOperationException($"Could not acquire SQL Server trip lock for trip {trainTripId} (sp_getapplock returned {lockResult}).");
        }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(RailOptDbContext).Assembly);
    }
}
