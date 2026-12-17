using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RailOpt.Application.Options;
using RailOpt.Domain.Entities;
using RailOpt.Domain.Enums;
using RailOpt.Domain.Rules;
using RailOpt.Infrastructure.Data;
using RailOpt.Infrastructure.Identity;

namespace RailOpt.Infrastructure.Seeders;

public static class DbSeeder
{
    public const string AdminRole = "Admin";
    public const string CustomerRole = "Customer";

    public static async Task SeedAsync(IServiceProvider serviceProvider, bool isDevelopment)
    {
        using var scope = serviceProvider.CreateScope();
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");
        var context = services.GetRequiredService<RailOptDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var configuration = services.GetRequiredService<IConfiguration>();
        var settings = services.GetRequiredService<IOptions<RailOptSettings>>().Value;

        await context.Database.MigrateAsync();

        await EnsureRoleAsync(roleManager, AdminRole);
        await EnsureRoleAsync(roleManager, CustomerRole);

        if (isDevelopment)
        {
            await SeedUsersAsync(userManager, configuration, logger);
        }

        await SeedRailwayDataAsync(context, userManager, configuration, settings, isDevelopment);
    }

    private static async Task EnsureRoleAsync(RoleManager<IdentityRole> roleManager, string roleName)
    {
        if (!await roleManager.RoleExistsAsync(roleName))
        {
            await roleManager.CreateAsync(new IdentityRole(roleName));
        }
    }

    private static async Task SeedUsersAsync(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger logger)
    {
        var adminEmail = configuration["Seed:AdminEmail"];
        var adminPassword = configuration["Seed:AdminPassword"];

        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var admin = await userManager.FindByEmailAsync(adminEmail);
            if (admin is null)
            {
                admin = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FullName = "RailOpt System Administrator",
                    PhoneNumber = "+201000000001",
                    EmailConfirmed = true
                };
                var result = await userManager.CreateAsync(admin, adminPassword);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(admin, AdminRole);
                    logger.LogInformation("Seeded development Admin user {Email}.", adminEmail);
                }
            }
        }
        else
        {
            logger.LogWarning("Seed:AdminEmail or Seed:AdminPassword not configured. Skipping Admin user seed.");
        }

        var customerEmail = configuration["Seed:CustomerEmail"];
        var customerPassword = configuration["Seed:CustomerPassword"];

        if (!string.IsNullOrWhiteSpace(customerEmail) && !string.IsNullOrWhiteSpace(customerPassword))
        {
            var customer = await userManager.FindByEmailAsync(customerEmail);
            if (customer is null)
            {
                customer = new ApplicationUser
                {
                    UserName = customerEmail,
                    Email = customerEmail,
                    FullName = "Demo Customer",
                    PhoneNumber = "+201000000002",
                    EmailConfirmed = true
                };
                var result = await userManager.CreateAsync(customer, customerPassword);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(customer, CustomerRole);
                    logger.LogInformation("Seeded development Customer user {Email}.", customerEmail);
                }
            }
        }
    }

    private static async Task SeedRailwayDataAsync(
        RailOptDbContext context,
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        RailOptSettings settings,
        bool isDevelopment)
    {
        // 1. Ensure Stations (additive & idempotent)
        var desiredStations = new List<Station>
        {
            new() { Name = "Cairo Ramses", Code = "CAI", City = "Cairo", IsActive = true },
            new() { Name = "Banha Central", Code = "BNH", City = "Banha", IsActive = true },
            new() { Name = "Tanta Junction", Code = "TNT", City = "Tanta", IsActive = true },
            new() { Name = "Damanhur", Code = "DMH", City = "Damanhur", IsActive = true },
            new() { Name = "Alexandria Misr", Code = "ALX", City = "Alexandria", IsActive = true },
            new() { Name = "Giza", Code = "GIZ", City = "Giza", IsActive = true },
            new() { Name = "Beni Suef", Code = "BSF", City = "Beni Suef", IsActive = true },
            new() { Name = "Minya", Code = "MNY", City = "Minya", IsActive = true },
            new() { Name = "Asyut", Code = "ASY", City = "Asyut", IsActive = true }
        };

        var existingStationCodes = await context.Stations.Select(s => s.Code).ToListAsync();
        var missingStations = desiredStations.Where(s => !existingStationCodes.Contains(s.Code)).ToList();
        if (missingStations.Count > 0)
        {
            context.Stations.AddRange(missingStations);
            await context.SaveChangesAsync();
        }

        var stationByCode = await context.Stations.ToDictionaryAsync(s => s.Code);

        // 2. Ensure Bidirectional Routes (CAI-ALX, ALX-CAI, CAI-ASY, ASY-CAI)
        var existingRouteCodes = await context.Routes.Select(r => r.Code).ToListAsync();
        var routesToAdd = new List<Route>();

        if (!existingRouteCodes.Contains("CAI-ALX"))
        {
            routesToAdd.Add(new Route
            {
                Name = "Cairo - Alexandria Express Line",
                Code = "CAI-ALX",
                Description = "Northern corridor connecting Cairo and Alexandria via Delta cities.",
                IsActive = true,
                RouteStations = new List<RouteStation>
                {
                    new() { StationId = stationByCode["CAI"].Id, Sequence = 1, DistanceFromPreviousKm = 0, StopDurationMinutes = 0 },
                    new() { StationId = stationByCode["BNH"].Id, Sequence = 2, DistanceFromPreviousKm = 45, StopDurationMinutes = 4 },
                    new() { StationId = stationByCode["TNT"].Id, Sequence = 3, DistanceFromPreviousKm = 42, StopDurationMinutes = 6 },
                    new() { StationId = stationByCode["DMH"].Id, Sequence = 4, DistanceFromPreviousKm = 61, StopDurationMinutes = 4 },
                    new() { StationId = stationByCode["ALX"].Id, Sequence = 5, DistanceFromPreviousKm = 60, StopDurationMinutes = 0 }
                }
            });
        }

        if (!existingRouteCodes.Contains("ALX-CAI"))
        {
            routesToAdd.Add(new Route
            {
                Name = "Alexandria - Cairo Return Express",
                Code = "ALX-CAI",
                Description = "Southbound northern corridor connecting Alexandria to Cairo Ramses hub.",
                IsActive = true,
                RouteStations = new List<RouteStation>
                {
                    new() { StationId = stationByCode["ALX"].Id, Sequence = 1, DistanceFromPreviousKm = 0, StopDurationMinutes = 0 },
                    new() { StationId = stationByCode["DMH"].Id, Sequence = 2, DistanceFromPreviousKm = 60, StopDurationMinutes = 4 },
                    new() { StationId = stationByCode["TNT"].Id, Sequence = 3, DistanceFromPreviousKm = 61, StopDurationMinutes = 6 },
                    new() { StationId = stationByCode["BNH"].Id, Sequence = 4, DistanceFromPreviousKm = 42, StopDurationMinutes = 4 },
                    new() { StationId = stationByCode["CAI"].Id, Sequence = 5, DistanceFromPreviousKm = 45, StopDurationMinutes = 0 }
                }
            });
        }

        if (!existingRouteCodes.Contains("CAI-ASY"))
        {
            routesToAdd.Add(new Route
            {
                Name = "Cairo - Asyut Nile Valley Line",
                Code = "CAI-ASY",
                Description = "Southern corridor connecting Cairo to Asyut.",
                IsActive = true,
                RouteStations = new List<RouteStation>
                {
                    new() { StationId = stationByCode["CAI"].Id, Sequence = 1, DistanceFromPreviousKm = 0, StopDurationMinutes = 0 },
                    new() { StationId = stationByCode["GIZ"].Id, Sequence = 2, DistanceFromPreviousKm = 18, StopDurationMinutes = 5 },
                    new() { StationId = stationByCode["BSF"].Id, Sequence = 3, DistanceFromPreviousKm = 105, StopDurationMinutes = 5 },
                    new() { StationId = stationByCode["MNY"].Id, Sequence = 4, DistanceFromPreviousKm = 122, StopDurationMinutes = 7 },
                    new() { StationId = stationByCode["ASY"].Id, Sequence = 5, DistanceFromPreviousKm = 130, StopDurationMinutes = 0 }
                }
            });
        }

        if (!existingRouteCodes.Contains("ASY-CAI"))
        {
            routesToAdd.Add(new Route
            {
                Name = "Asyut - Cairo Nile Valley Return",
                Code = "ASY-CAI",
                Description = "Northbound southern corridor connecting Asyut to Cairo Ramses hub.",
                IsActive = true,
                RouteStations = new List<RouteStation>
                {
                    new() { StationId = stationByCode["ASY"].Id, Sequence = 1, DistanceFromPreviousKm = 0, StopDurationMinutes = 0 },
                    new() { StationId = stationByCode["MNY"].Id, Sequence = 2, DistanceFromPreviousKm = 130, StopDurationMinutes = 7 },
                    new() { StationId = stationByCode["BSF"].Id, Sequence = 3, DistanceFromPreviousKm = 122, StopDurationMinutes = 5 },
                    new() { StationId = stationByCode["GIZ"].Id, Sequence = 4, DistanceFromPreviousKm = 105, StopDurationMinutes = 5 },
                    new() { StationId = stationByCode["CAI"].Id, Sequence = 5, DistanceFromPreviousKm = 18, StopDurationMinutes = 0 }
                }
            });
        }

        if (routesToAdd.Count > 0)
        {
            context.Routes.AddRange(routesToAdd);
            await context.SaveChangesAsync();
        }

        var routeByCode = await context.Routes
            .Include(r => r.RouteStations)
            .ToDictionaryAsync(r => r.Code);

        // 3. Ensure Trains
        var carriageCapacity = settings.DefaultCarriageCapacity > 0 ? settings.DefaultCarriageCapacity : 60;
        var existingTrainNumbers = await context.Trains.Select(t => t.TrainNumber).ToListAsync();
        var trainsToAdd = new List<Train>();

        if (!existingTrainNumbers.Contains("RO-101"))
            trainsToAdd.Add(CreateTrainWithCarriages("RO-101", "Nile Arrow Express", "High-speed express train", 3, carriageCapacity));
        if (!existingTrainNumbers.Contains("RO-205"))
            trainsToAdd.Add(CreateTrainWithCarriages("RO-205", "Delta Regional", "Standard regional passenger train", 2, carriageCapacity));
        if (!existingTrainNumbers.Contains("RO-309"))
            trainsToAdd.Add(CreateTrainWithCarriages("RO-309", "Upper Egypt Star", "Long-distance corridor train", 3, carriageCapacity));
        if (!existingTrainNumbers.Contains("RO-412"))
            trainsToAdd.Add(CreateTrainWithCarriages("RO-412", "Mediterranean Express", "High-speed return express", 3, carriageCapacity));

        if (trainsToAdd.Count > 0)
        {
            context.Trains.AddRange(trainsToAdd);
            await context.SaveChangesAsync();
        }

        var trainByNumber = await context.Trains.ToDictionaryAsync(t => t.TrainNumber);

        // 4. Ensure Upcoming Trips (Today+1 and Today+2) with clean transfer connections at Cairo (CAI)
        var day1 = DateTime.Today.AddDays(1);
        var day2 = DateTime.Today.AddDays(2);

        var desiredTrips = new (string TrainNum, string RouteCode, DateTime Dep, decimal Speed)[]
        {
            // Day 1: CAI -> ALX
            ("RO-101", "CAI-ALX", day1.AddHours(7).AddMinutes(30), 120m),
            ("RO-205", "CAI-ALX", day1.AddHours(10).AddMinutes(0), 90m),
            // Day 1: ALX -> CAI (arrives CAI ~08:58 so connects into 09:45 CAI -> ASY!)
            ("RO-412", "ALX-CAI", day1.AddHours(7).AddMinutes(0), 120m),
            ("RO-205", "ALX-CAI", day1.AddHours(14).AddMinutes(0), 95m),
            // Day 1: CAI -> ASY
            ("RO-309", "CAI-ASY", day1.AddHours(9).AddMinutes(45), 110m),
            ("RO-101", "CAI-ASY", day1.AddHours(13).AddMinutes(30), 120m),
            // Day 1: ASY -> CAI (arrives CAI ~10:15 so connects into 11:00 or 10:00? Dep 06:30 at 115km/h -> ~3.45h -> ~10:00, connects into 11:15 CAI->ALX)
            ("RO-309", "ASY-CAI", day1.AddHours(6).AddMinutes(30), 115m),
            ("RO-101", "CAI-ALX", day1.AddHours(11).AddMinutes(15), 120m),

            // Day 2: Full bidirectional & transfer coverage
            ("RO-101", "CAI-ALX", day2.AddHours(8).AddMinutes(0), 125m),
            ("RO-412", "ALX-CAI", day2.AddHours(7).AddMinutes(0), 120m),
            ("RO-309", "CAI-ASY", day2.AddHours(9).AddMinutes(45), 110m),
            ("RO-309", "ASY-CAI", day2.AddHours(6).AddMinutes(30), 115m),
            ("RO-205", "CAI-ALX", day2.AddHours(11).AddMinutes(15), 100m)
        };

        var addedTrips = new List<TrainTrip>();
        foreach (var spec in desiredTrips)
        {
            var train = trainByNumber[spec.TrainNum];
            var route = routeByCode[spec.RouteCode];
            var exists = await context.TrainTrips.AnyAsync(t =>
                t.TrainId == train.Id &&
                t.RouteId == route.Id &&
                t.DepartureDateTime == spec.Dep);

            if (!exists)
            {
                var trip = CreateTrip(train.Id, route, spec.Dep, spec.Speed);
                context.TrainTrips.Add(trip);
                addedTrips.Add(trip);
            }
        }

        if (addedTrips.Count > 0)
        {
            await context.SaveChangesAsync();
        }

        // 5. Backfill any existing tickets missing ValidationToken
        var missingTokens = await context.Tickets.Where(t => t.ValidationToken == "").ToListAsync();
        if (missingTokens.Count > 0)
        {
            foreach (var ticket in missingTokens)
            {
                ticket.ValidationToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            }
            await context.SaveChangesAsync();
        }

        // 6. Seed a sample booking + payment + notification if demo customer exists and no bookings exist
        if (isDevelopment && !await context.Bookings.AnyAsync())
        {
            var customerEmail = configuration["Seed:CustomerEmail"];
            if (!string.IsNullOrWhiteSpace(customerEmail))
            {
                var customer = await userManager.FindByEmailAsync(customerEmail);
                var firstTrip = await context.TrainTrips
                    .Where(t => t.Route.Code == "CAI-ALX")
                    .OrderBy(t => t.DepartureDateTime)
                    .FirstOrDefaultAsync();

                if (customer is not null && firstTrip is not null)
                {
                    var seats = await context.Seats
                        .Include(s => s.Carriage)
                        .Where(s => s.Carriage.TrainId == firstTrip.TrainId)
                        .OrderBy(s => s.SeatNumber)
                        .Take(2)
                        .ToListAsync();

                    var ticketPrice = PricingRules.CalculateTicketPrice(87m, settings.PricePerKm); // CAI (1) -> TNT (3) = 87 km
                    var now = DateTime.UtcNow;
                    var booking = new Booking
                    {
                        BookingReference = "RB-DEMO-0001",
                        CustomerId = customer.Id,
                        CustomerNameSnapshot = customer.FullName,
                        CustomerEmailSnapshot = customer.Email ?? string.Empty,
                        CustomerPhoneSnapshot = customer.PhoneNumber ?? string.Empty,
                        TrainTripId = firstTrip.Id,
                        SourceStationId = stationByCode["CAI"].Id,
                        DestinationStationId = stationByCode["TNT"].Id,
                        SourceSequence = 1,
                        DestinationSequence = 3,
                        NumberOfSeats = seats.Count,
                        TotalPrice = ticketPrice * seats.Count,
                        Status = BookingStatus.Confirmed,
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    context.Bookings.Add(booking);
                    await context.SaveChangesAsync();

                    for (var i = 0; i < seats.Count; i++)
                    {
                        var reservation = new SeatReservation
                        {
                            BookingId = booking.Id,
                            TrainTripId = firstTrip.Id,
                            SeatId = seats[i].Id,
                            StartSequence = 1,
                            EndSequence = 3,
                            Status = ReservationStatus.Active
                        };
                        context.SeatReservations.Add(reservation);
                        await context.SaveChangesAsync();

                        context.Tickets.Add(new Ticket
                        {
                            TicketNumber = $"TKT-DEMO-000{i + 1}",
                            ValidationToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)),
                            BookingId = booking.Id,
                            CustomerId = customer.Id,
                            TrainTripId = firstTrip.Id,
                            SeatReservationId = reservation.Id,
                            SeatId = seats[i].Id,
                            SourceStationId = stationByCode["CAI"].Id,
                            DestinationStationId = stationByCode["TNT"].Id,
                            Price = ticketPrice,
                            Status = TicketStatus.Active,
                            IssuedAt = now
                        });
                    }

                    context.PaymentTransactions.Add(new PaymentTransaction
                    {
                        TransactionReference = "PAY-DEMO-0001",
                        BookingId = booking.Id,
                        CustomerId = customer.Id,
                        Amount = booking.TotalPrice,
                        Currency = "EGP",
                        PaymentMethod = PaymentMethod.SimulatedStripe,
                        CardLast4 = "SIMU",
                        Status = PaymentStatus.Succeeded,
                        TransactionType = PaymentTransactionType.Charge,
                        ProviderReference = "ch_demo_railopt_0001",
                        Notes = "Initial demo booking payment",
                        CreatedAt = now
                    });

                    context.NotificationLogs.Add(new NotificationLog
                    {
                        BookingId = booking.Id,
                        CustomerId = customer.Id,
                        Recipient = customer.Email ?? "customer@railopt.local",
                        Channel = NotificationChannel.Email,
                        EventType = NotificationEventType.BookingConfirmed,
                        Subject = "Booking Confirmed: RB-DEMO-0001",
                        Message = "Your RailOpt demo booking RB-DEMO-0001 (Cairo Ramses -> Tanta Junction, 2 seats) is confirmed.",
                        Status = NotificationStatus.Logged,
                        CreatedAt = now
                    });

                    await context.SaveChangesAsync();
                }
            }
        }
    }

    private static Train CreateTrainWithCarriages(string number, string name, string description, int carriageCount, int capacityPerCarriage)
    {
        var train = new Train
        {
            TrainNumber = number,
            Name = name,
            Description = description,
            IsActive = true
        };

        var nextGlobalSeat = 1;
        for (var c = 1; c <= carriageCount; c++)
        {
            var carriage = new TrainCarriage
            {
                CarriageNumber = c,
                Capacity = capacityPerCarriage,
                Seats = SeatNumberingRules.GenerateSeatsForCarriage(0, capacityPerCarriage, nextGlobalSeat)
            };
            nextGlobalSeat += capacityPerCarriage;
            train.Carriages.Add(carriage);
        }

        return train;
    }

    private static TrainTrip CreateTrip(int trainId, Route route, DateTime departure, decimal speedKmh)
    {
        var schedules = ScheduleCalculator.CalculateSchedules(0, departure, speedKmh, route.RouteStations.ToList());
        return new TrainTrip
        {
            TrainId = trainId,
            RouteId = route.Id,
            DepartureDateTime = departure,
            BaseSpeedKmh = speedKmh,
            Status = TripStatus.Scheduled,
            CreatedAt = DateTime.UtcNow,
            Schedules = schedules
        };
    }
}
