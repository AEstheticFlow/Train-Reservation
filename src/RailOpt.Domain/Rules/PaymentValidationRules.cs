using System.Text.RegularExpressions;
using RailOpt.Domain.Enums;

namespace RailOpt.Domain.Rules;

public static class PaymentValidationRules
{
    public static bool ValidateLuhn(string? cardNumber)
    {
        if (string.IsNullOrWhiteSpace(cardNumber))
            return false;

        var digits = Regex.Replace(cardNumber, @"[\s\-]", string.Empty);
        if (digits.Length < 13 || digits.Length > 19 || !digits.All(char.IsDigit))
            return false;

        var sum = 0;
        var alternate = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var n = digits[i] - '0';
            if (alternate)
            {
                n *= 2;
                if (n > 9) n -= 9;
            }
            sum += n;
            alternate = !alternate;
        }
        return sum % 10 == 0;
    }

    public static string ValidatePaymentInput(
        PaymentMethod method,
        string? cardNumber,
        string? expiry,
        string? cvv,
        string? walletPhone)
    {
        if (method == PaymentMethod.SimulatedStripe)
            return "SIMU";

        if (method == PaymentMethod.MobileWallet)
        {
            var cleanedPhone = Regex.Replace(walletPhone?.Trim() ?? string.Empty, @"[\s\-\(\)]", string.Empty);
            if (!Regex.IsMatch(cleanedPhone, @"^\+?\d{7,15}$"))
                throw new DomainException("Please enter a valid mobile wallet phone number (7 to 15 digits).");
            return cleanedPhone[^4..];
        }

        // CreditCard / DebitCard
        var digits = Regex.Replace(cardNumber ?? string.Empty, @"[\s\-]", string.Empty);
        if (!ValidateLuhn(digits))
            throw new DomainException("Invalid card number. Please check the card digits and try again.");

        if (string.IsNullOrWhiteSpace(expiry) || !Regex.IsMatch(expiry.Trim(), @"^(0[1-9]|1[0-2])\/(\d{2}|\d{4})$"))
            throw new DomainException("Invalid card expiry date. Use MM/YY format.");

        var parts = expiry.Trim().Split('/');
        var month = int.Parse(parts[0]);
        var year = parts[1].Length == 2 ? 2000 + int.Parse(parts[1]) : int.Parse(parts[1]);
        var expEnd = new DateTime(year, month, DateTime.DaysInMonth(year, month), 23, 59, 59, DateTimeKind.Utc);
        if (expEnd < DateTime.UtcNow)
            throw new DomainException("The payment card has expired.");

        var cleanCvv = cvv?.Trim() ?? string.Empty;
        if (!Regex.IsMatch(cleanCvv, @"^\d{3,4}$"))
            throw new DomainException("Invalid CVV security code (3 or 4 digits required).");

        return digits[^4..];
    }
}
