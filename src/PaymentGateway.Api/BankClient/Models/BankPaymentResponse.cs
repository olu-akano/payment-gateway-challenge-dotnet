using System.Text.Json.Serialization;

namespace PaymentGateway.Api.BankClient.Models;

public class BankPaymentResponse
{
    [JsonPropertyName("authorized")]
    public bool Authorized { get; init; }

    [JsonPropertyName("authorization_code")]
    public string AuthorizationCode { get; init; } = string.Empty;
}
