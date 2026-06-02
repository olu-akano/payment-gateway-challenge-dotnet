using System.Net.Http.Json;
using PaymentGateway.Api.BankClient.Models;

namespace PaymentGateway.Api.BankClient;

public class BankClient : IBankClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<BankClient> _logger;

    public BankClient(HttpClient httpClient, ILogger<BankClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    /// <summary>
    /// Returns null when no definitive authorization decision could be obtained
    /// (the bank signaled unavailability, returned an unexpected status, timed out,
    /// or was unreachable). The caller maps this to a 502 so the merchant can retry.
    /// </summary>
    public async Task<BankPaymentResponse?> ProcessPaymentAsync(BankPaymentRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/payments", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Acquiring bank returned non-success status {StatusCode}", (int)response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<BankPaymentResponse>(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            _logger.LogError(ex, "Failed to reach the acquiring bank");
            return null;
        }
    }
}
