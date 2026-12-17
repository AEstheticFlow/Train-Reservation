using RailOpt.Domain.Entities;
using RailOpt.Domain.Enums;
using RailOpt.Domain.Rules;

namespace RailOpt.Domain.Tests;

public class DomainRulesTests
{
    [Fact]
    public void RouteRules_ValidRoute_PassesAndComputesDistance()
    {
        var route = new Route
        {
            Name = "Cairo - Alexandria",
            Code = "CAI-ALX",
            RouteStations = new List<RouteStation>
            {
                new() { StationId = 1, Sequence = 1, DistanceFromPreviousKm = 0, StopDurationMinutes = 0 },
                new() { StationId = 2, Sequence = 2, DistanceFromPreviousKm = 90, StopDurationMinutes = 5 },
                new() { StationId = 3, Sequence = 3, DistanceFromPreviousKm = 120, StopDurationMinutes = 0 }
            }
        };

        RouteRules.ValidateRouteStations(route.RouteStations.ToList());
        Assert.Equal(210m, route.GetTotalDistanceKm());
    }

    [Fact]
    public void RouteRules_LessThanTwoStations_ThrowsDomainException()
    {
        var stations = new List<RouteStation>
        {
            new() { StationId = 1, Sequence = 1, DistanceFromPreviousKm = 0, StopDurationMinutes = 0 }
        };

        Assert.Throws<DomainException>(() => RouteRules.ValidateRouteStations(stations));
    }

    [Fact]
    public void RouteRules_DuplicateStation_ThrowsDomainException()
    {
        var stations = new List<RouteStation>
        {
            new() { StationId = 1, Sequence = 1, DistanceFromPreviousKm = 0, StopDurationMinutes = 0 },
            new() { StationId = 1, Sequence = 2, DistanceFromPreviousKm = 50, StopDurationMinutes = 5 }
        };

        Assert.Throws<DomainException>(() => RouteRules.ValidateRouteStations(stations));
    }

    [Fact]
    public void RouteRules_NonZeroFirstDistanceOrZeroSegmentDistance_ThrowsDomainException()
    {
        var invalidFirst = new List<RouteStation>
        {
            new() { StationId = 1, Sequence = 1, DistanceFromPreviousKm = 10, StopDurationMinutes = 0 },
            new() { StationId = 2, Sequence = 2, DistanceFromPreviousKm = 50, StopDurationMinutes = 5 }
        };
        Assert.Throws<DomainException>(() => RouteRules.ValidateRouteStations(invalidFirst));

        var invalidSecond = new List<RouteStation>
        {
            new() { StationId = 1, Sequence = 1, DistanceFromPreviousKm = 0, StopDurationMinutes = 0 },
            new() { StationId = 2, Sequence = 2, DistanceFromPreviousKm = 0, StopDurationMinutes = 5 }
        };
        Assert.Throws<DomainException>(() => RouteRules.ValidateRouteStations(invalidSecond));
    }

    [Fact]
    public void SeatNumberingRules_GeneratesGlobalSequentialNumbersAcrossCarriages()
    {
        var c1Seats = SeatNumberingRules.GenerateSeatsForCarriage(1, 60, 1);
        var c2Seats = SeatNumberingRules.GenerateSeatsForCarriage(2, 60, 61);

        Assert.Equal(1, c1Seats.First().SeatNumber);
        Assert.Equal(60, c1Seats.Last().SeatNumber);
        Assert.Equal(61, c2Seats.First().SeatNumber);
        Assert.Equal(120, c2Seats.Last().SeatNumber);
        Assert.Equal(1, c2Seats.First().RowNumber);
        Assert.Equal(1, c2Seats.First().ColumnNumber);
    }

    [Theory]
    [InlineData(1, 3, 3, 4, false)] // [1,3) and [3,4) touch at 3, do not overlap
    [InlineData(1, 3, 2, 4, true)]  // [1,3) and [2,4) overlap on [2,3)
    [InlineData(2, 4, 1, 3, true)]
    [InlineData(1, 4, 2, 3, true)]
    [InlineData(1, 2, 3, 4, false)]
    public void SegmentOverlapRules_DetectsHalfOpenIntervalOverlap(int s1, int e1, int s2, int e2, bool expected)
    {
        Assert.Equal(expected, SegmentOverlapRules.IntervalsOverlap(s1, e1, s2, e2));
    }

    [Fact]
    public void ScheduleCalculator_ComputesArrivalDepartureAndCumulativeDistance()
    {
        var departure = new DateTime(2026, 12, 20, 8, 0, 0);
        var routeStations = new List<RouteStation>
        {
            new() { StationId = 1, Sequence = 1, DistanceFromPreviousKm = 0, StopDurationMinutes = 0 },
            new() { StationId = 2, Sequence = 2, DistanceFromPreviousKm = 100, StopDurationMinutes = 10 },
            new() { StationId = 3, Sequence = 3, DistanceFromPreviousKm = 50, StopDurationMinutes = 0 }
        };

        var schedules = ScheduleCalculator.CalculateSchedules(1, departure, 100m, routeStations);

        Assert.Equal(3, schedules.Count);
        Assert.Equal(departure, schedules[0].DepartureDateTime);
        Assert.Equal(departure.AddMinutes(60), schedules[1].ArrivalDateTime);
        Assert.Equal(departure.AddMinutes(70), schedules[1].DepartureDateTime);
        Assert.Equal(100m, schedules[1].CumulativeDistanceKm);
        Assert.Equal(departure.AddMinutes(100), schedules[2].ArrivalDateTime);
        Assert.Null(schedules[2].DepartureDateTime);
        Assert.Equal(150m, schedules[2].CumulativeDistanceKm);
    }

    [Fact]
    public void PricingRules_CalculatesDistanceBasedPrice()
    {
        var price = PricingRules.CalculateTicketPrice(150m, 0.75m);
        Assert.Equal(112.50m, price);
    }

    [Fact]
    public void PaymentValidationRules_ValidatesLuhnCardsExpiryAndWallet()
    {
        Assert.True(PaymentValidationRules.ValidateLuhn("4111111111111111"));
        Assert.False(PaymentValidationRules.ValidateLuhn("4111111111111112"));

        var cardLast4 = PaymentValidationRules.ValidatePaymentInput(PaymentMethod.CreditCard, "4111 1111 1111 1111", "12/30", "123", null);
        Assert.Equal("1111", cardLast4);

        var walletLast4 = PaymentValidationRules.ValidatePaymentInput(PaymentMethod.MobileWallet, null, null, null, "+201001234567");
        Assert.Equal("4567", walletLast4);

        var simu = PaymentValidationRules.ValidatePaymentInput(PaymentMethod.SimulatedStripe, null, null, null, null);
        Assert.Equal("SIMU", simu);

        Assert.Throws<DomainException>(() => PaymentValidationRules.ValidatePaymentInput(PaymentMethod.CreditCard, "4111111111111112", "12/30", "123", null));
        Assert.Throws<DomainException>(() => PaymentValidationRules.ValidatePaymentInput(PaymentMethod.CreditCard, "4111111111111111", "01/20", "123", null));
        Assert.Throws<DomainException>(() => PaymentValidationRules.ValidatePaymentInput(PaymentMethod.MobileWallet, null, null, null, "123"));
    }
}
