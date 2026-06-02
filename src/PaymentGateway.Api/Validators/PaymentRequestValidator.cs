using FluentValidation;
using PaymentGateway.Api.Models.Requests;

namespace PaymentGateway.Api.Validators;

public class PaymentRequestValidator : AbstractValidator<PaymentRequest>
{
    private static readonly HashSet<string> SupportedCurrencies = ["USD", "GBP", "EUR"];

    private readonly DateOnly _today;

    public PaymentRequestValidator(TimeProvider timeProvider)
    {
        _today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        RuleFor(x => x.CardNumber)
            .NotEmpty()
            .Length(14, 19)
            .Matches("^[0-9]+$").WithMessage("'Card Number' must contain only numeric characters.");

        RuleFor(x => x.ExpiryMonth)
            .InclusiveBetween(1, 12);

        RuleFor(x => x.ExpiryYear)
            .GreaterThanOrEqualTo(_today.Year)
            .WithMessage("'Expiry Year' must not be in the past.");

        RuleFor(x => x)
            .Must(NotBeExpired)
            .WithName("Expiry")
            .WithMessage("The card has expired.");

        RuleFor(x => x.Currency)
            .NotEmpty()
            .Must(SupportedCurrencies.Contains)
            .WithMessage($"'Currency' must be one of: {string.Join(", ", SupportedCurrencies)}.");

        RuleFor(x => x.Amount)
            .GreaterThan(0);

        RuleFor(x => x.Cvv)
            .NotEmpty()
            .Length(3, 4)
            .Matches("^[0-9]+$").WithMessage("'CVV' must contain only numeric characters.");
    }

    private bool NotBeExpired(PaymentRequest request)
    {
        // Defer invalid month/year to their dedicated rules and avoid a DateOnly ctor throw.
        if (request.ExpiryMonth is < 1 or > 12) return true;
        if (request.ExpiryYear is < 1 or > 9999) return true;

        var endOfExpiryMonth = new DateOnly(request.ExpiryYear, request.ExpiryMonth, 1).AddMonths(1).AddDays(-1);
        return endOfExpiryMonth >= _today;
    }
}
