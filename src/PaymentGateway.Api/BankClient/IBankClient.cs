using PaymentGateway.Api.BankClient.Models;

namespace PaymentGateway.Api.BankClient;

public interface IBankClient
{
    /// <summary>
    /// Returns null when the bank is unavailable (503).
    /// </summary>
    Task<BankPaymentResponse?> ProcessPaymentAsync(BankPaymentRequest request, CancellationToken cancellationToken = default);
}
