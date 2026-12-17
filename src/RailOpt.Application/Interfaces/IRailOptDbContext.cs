using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RailOpt.Domain.Entities;

namespace RailOpt.Application.Interfaces;

public interface IRailOptDbContext
{
    DbSet<Station> Stations { get; }
    DbSet<Route> Routes { get; }
    DbSet<RouteStation> RouteStations { get; }
    DbSet<Train> Trains { get; }
    DbSet<TrainCarriage> TrainCarriages { get; }
    DbSet<Seat> Seats { get; }
    DbSet<TrainTrip> TrainTrips { get; }
    DbSet<TripSchedule> TripSchedules { get; }
    DbSet<Booking> Bookings { get; }
    DbSet<SeatReservation> SeatReservations { get; }
    DbSet<Ticket> Tickets { get; }
    DbSet<PaymentTransaction> PaymentTransactions { get; }
    DbSet<NotificationLog> NotificationLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
    Task AcquireTripLockAsync(int trainTripId, CancellationToken cancellationToken = default);
}
