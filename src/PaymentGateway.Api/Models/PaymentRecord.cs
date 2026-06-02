using PaymentGateway.Api.Enums;

namespace PaymentGateway.Api.Models;

public record PaymentRecord(
    Guid Id,
    PaymentStatus Status,
    string CardNumberLastFour,
    int ExpiryMonth,
    int ExpiryYear,
    string Currency,
    int Amount,
    string? AuthorizationCode
);
