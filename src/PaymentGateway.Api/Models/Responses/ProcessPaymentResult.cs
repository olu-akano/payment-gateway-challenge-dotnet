namespace PaymentGateway.Api.Models.Responses;

public record ProcessPaymentResult
{
    public static ProcessPaymentResult Authorized(PaymentResponse payment) =>
        new() { Outcome = PaymentOutcome.Authorized, Payment = payment };

    public static ProcessPaymentResult Declined(PaymentResponse payment) =>
        new() { Outcome = PaymentOutcome.Declined, Payment = payment };

    public static ProcessPaymentResult Rejected(IEnumerable<string> errors) =>
        new() { Outcome = PaymentOutcome.Rejected, Errors = errors.ToList() };

    public static ProcessPaymentResult BankUnavailable() =>
        new() { Outcome = PaymentOutcome.BankUnavailable };

    public PaymentOutcome Outcome { get; private init; }
    public PaymentResponse? Payment { get; private init; }
    public IReadOnlyList<string> Errors { get; private init; } = [];
}

public enum PaymentOutcome
{
    Authorized,
    Declined,
    Rejected,
    BankUnavailable
}
