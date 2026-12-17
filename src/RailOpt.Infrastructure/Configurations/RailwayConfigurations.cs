using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RailOpt.Domain.Entities;
using RailOpt.Infrastructure.Identity;

namespace RailOpt.Infrastructure.Configurations;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(u => u.FullName).HasMaxLength(150).IsRequired();
        builder.Property(u => u.PhoneNumber).HasMaxLength(30);
        builder.HasIndex(u => u.Email).IsUnique();
        builder.HasIndex(u => u.PhoneNumber);
    }
}

public class StationConfiguration : IEntityTypeConfiguration<Station>
{
    public void Configure(EntityTypeBuilder<Station> builder)
    {
        builder.Property(s => s.Name).HasMaxLength(120).IsRequired();
        builder.Property(s => s.Code).HasMaxLength(20).IsRequired();
        builder.Property(s => s.City).HasMaxLength(100).IsRequired();
        builder.HasIndex(s => s.Name).IsUnique();
        builder.HasIndex(s => s.Code).IsUnique();
    }
}

public class RouteConfiguration : IEntityTypeConfiguration<Route>
{
    public void Configure(EntityTypeBuilder<Route> builder)
    {
        builder.Property(r => r.Name).HasMaxLength(150).IsRequired();
        builder.Property(r => r.Code).HasMaxLength(30).IsRequired();
        builder.Property(r => r.Description).HasMaxLength(500);
        builder.HasIndex(r => r.Code).IsUnique();
    }
}

public class RouteStationConfiguration : IEntityTypeConfiguration<RouteStation>
{
    public void Configure(EntityTypeBuilder<RouteStation> builder)
    {
        builder.Property(rs => rs.DistanceFromPreviousKm).HasPrecision(10, 2);

        builder.HasIndex(rs => new { rs.RouteId, rs.Sequence }).IsUnique();
        builder.HasIndex(rs => new { rs.RouteId, rs.StationId }).IsUnique();

        builder.HasOne(rs => rs.Route)
            .WithMany(r => r.RouteStations)
            .HasForeignKey(rs => rs.RouteId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(rs => rs.Station)
            .WithMany(s => s.RouteStations)
            .HasForeignKey(rs => rs.StationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class TrainConfiguration : IEntityTypeConfiguration<Train>
{
    public void Configure(EntityTypeBuilder<Train> builder)
    {
        builder.Property(t => t.TrainNumber).HasMaxLength(30).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(120).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.HasIndex(t => t.TrainNumber).IsUnique();
    }
}

public class TrainCarriageConfiguration : IEntityTypeConfiguration<TrainCarriage>
{
    public void Configure(EntityTypeBuilder<TrainCarriage> builder)
    {
        builder.HasIndex(c => new { c.TrainId, c.CarriageNumber }).IsUnique();

        builder.HasOne(c => c.Train)
            .WithMany(t => t.Carriages)
            .HasForeignKey(c => c.TrainId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class SeatConfiguration : IEntityTypeConfiguration<Seat>
{
    public void Configure(EntityTypeBuilder<Seat> builder)
    {
        builder.HasIndex(s => new { s.CarriageId, s.RowNumber, s.ColumnNumber }).IsUnique();
        builder.HasIndex(s => new { s.CarriageId, s.SeatNumber }).IsUnique();

        builder.HasOne(s => s.Carriage)
            .WithMany(c => c.Seats)
            .HasForeignKey(s => s.CarriageId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class TrainTripConfiguration : IEntityTypeConfiguration<TrainTrip>
{
    public void Configure(EntityTypeBuilder<TrainTrip> builder)
    {
        builder.Property(t => t.BaseSpeedKmh).HasPrecision(8, 2);
        builder.HasIndex(t => t.DepartureDateTime);

        builder.HasOne(t => t.Train)
            .WithMany(tr => tr.TrainTrips)
            .HasForeignKey(t => t.TrainId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Route)
            .WithMany(r => r.TrainTrips)
            .HasForeignKey(t => t.RouteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class TripScheduleConfiguration : IEntityTypeConfiguration<TripSchedule>
{
    public void Configure(EntityTypeBuilder<TripSchedule> builder)
    {
        builder.Property(s => s.CumulativeDistanceKm).HasPrecision(10, 2);
        builder.HasIndex(s => new { s.TrainTripId, s.Sequence }).IsUnique();
        builder.HasIndex(s => new { s.StationId, s.DepartureDateTime });

        builder.HasOne(s => s.TrainTrip)
            .WithMany(t => t.Schedules)
            .HasForeignKey(s => s.TrainTripId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.Station)
            .WithMany()
            .HasForeignKey(s => s.StationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.Property(b => b.BookingReference).HasMaxLength(30).IsRequired();
        builder.Property(b => b.CustomerId).HasMaxLength(450).IsRequired();
        builder.Property(b => b.CustomerNameSnapshot).HasMaxLength(150).IsRequired();
        builder.Property(b => b.CustomerEmailSnapshot).HasMaxLength(256).IsRequired();
        builder.Property(b => b.CustomerPhoneSnapshot).HasMaxLength(30).IsRequired();
        builder.Property(b => b.TotalPrice).HasPrecision(18, 2);

        builder.HasIndex(b => b.BookingReference).IsUnique();
        builder.HasIndex(b => b.CustomerId);
        builder.HasIndex(b => b.TrainTripId);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(b => b.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.TrainTrip)
            .WithMany(t => t.Bookings)
            .HasForeignKey(b => b.TrainTripId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.SourceStation)
            .WithMany()
            .HasForeignKey(b => b.SourceStationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.DestinationStation)
            .WithMany()
            .HasForeignKey(b => b.DestinationStationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class SeatReservationConfiguration : IEntityTypeConfiguration<SeatReservation>
{
    public void Configure(EntityTypeBuilder<SeatReservation> builder)
    {
        builder.HasIndex(r => new { r.TrainTripId, r.SeatId, r.Status });
        builder.HasIndex(r => r.BookingId);

        builder.HasOne(r => r.Booking)
            .WithMany(b => b.SeatReservations)
            .HasForeignKey(r => r.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.TrainTrip)
            .WithMany(t => t.SeatReservations)
            .HasForeignKey(r => r.TrainTripId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Seat)
            .WithMany(s => s.SeatReservations)
            .HasForeignKey(r => r.SeatId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.Property(t => t.TicketNumber).HasMaxLength(40).IsRequired();
        builder.Property(t => t.ValidationToken).HasMaxLength(64).IsRequired();
        builder.Property(t => t.CustomerId).HasMaxLength(450).IsRequired();
        builder.Property(t => t.Price).HasPrecision(18, 2);

        builder.HasIndex(t => t.TicketNumber).IsUnique();
        builder.HasIndex(t => t.ValidationToken).IsUnique();
        builder.HasIndex(t => t.BookingId);
        builder.HasIndex(t => t.CustomerId);
        builder.HasIndex(t => t.SeatReservationId).IsUnique();

        builder.HasOne(t => t.Booking)
            .WithMany(b => b.Tickets)
            .HasForeignKey(t => t.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(t => t.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.TrainTrip)
            .WithMany()
            .HasForeignKey(t => t.TrainTripId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.SeatReservation)
            .WithOne(sr => sr.Ticket)
            .HasForeignKey<Ticket>(t => t.SeatReservationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Seat)
            .WithMany()
            .HasForeignKey(t => t.SeatId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.SourceStation)
            .WithMany()
            .HasForeignKey(t => t.SourceStationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.DestinationStation)
            .WithMany()
            .HasForeignKey(t => t.DestinationStationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.Property(p => p.TransactionReference).HasMaxLength(40).IsRequired();
        builder.Property(p => p.CustomerId).HasMaxLength(450).IsRequired();
        builder.Property(p => p.Amount).HasPrecision(18, 2);
        builder.Property(p => p.Currency).HasMaxLength(10).IsRequired();
        builder.Property(p => p.CardLast4).HasMaxLength(10);
        builder.Property(p => p.ProviderReference).HasMaxLength(80).IsRequired();
        builder.Property(p => p.Notes).HasMaxLength(500);

        builder.HasIndex(p => p.TransactionReference).IsUnique();
        builder.HasIndex(p => p.BookingId);
        builder.HasIndex(p => p.CustomerId);
        builder.HasIndex(p => p.CreatedAt);

        builder.HasOne(p => p.Booking)
            .WithMany(b => b.PaymentTransactions)
            .HasForeignKey(p => p.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(p => p.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class NotificationLogConfiguration : IEntityTypeConfiguration<NotificationLog>
{
    public void Configure(EntityTypeBuilder<NotificationLog> builder)
    {
        builder.Property(n => n.CustomerId).HasMaxLength(450).IsRequired();
        builder.Property(n => n.Recipient).HasMaxLength(256).IsRequired();
        builder.Property(n => n.Subject).HasMaxLength(200).IsRequired();
        builder.Property(n => n.Message).HasMaxLength(2000).IsRequired();

        builder.HasIndex(n => n.CustomerId);
        builder.HasIndex(n => n.BookingId);
        builder.HasIndex(n => n.CreatedAt);

        builder.HasOne(n => n.Booking)
            .WithMany()
            .HasForeignKey(n => n.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(n => n.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
