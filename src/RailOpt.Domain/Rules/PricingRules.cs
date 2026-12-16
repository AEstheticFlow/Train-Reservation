namespace RailOpt.Domain.Rules;

public static class PricingRules
{
    public static decimal CalculateTicketPrice(decimal journeyDistanceKm, decimal pricePerKm)
    {
        if (journeyDistanceKm <= 0)
            throw new DomainException("Journey distance must be positive.");
        if (pricePerKm < 0)
            throw new DomainException("Price per km cannot be negative.");

        return Math.Round(journeyDistanceKm * pricePerKm, 2, MidpointRounding.AwayFromZero);
    }
}
