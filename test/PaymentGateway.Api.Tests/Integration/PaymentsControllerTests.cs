using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PaymentGateway.Api.BankClient;
using PaymentGateway.Api.BankClient.Models;
using PaymentGateway.Api.Enums;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;

namespace PaymentGateway.Api.Tests.Integration;

public class PaymentsControllerTests
{
    private static PaymentRequest ValidRequest(string cardNumber = "2222405343248877") => new(
        CardNumber: cardNumber,
        ExpiryMonth: 12,
        ExpiryYear: DateTime.UtcNow.Year + 1,
        Currency: "GBP",
        Amount: 100,
        Cvv: "123"
    );

    private HttpClient CreateClient(IBankClient? bankClient = null)
    {
        bankClient ??= Substitute.For<IBankClient>();

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
                builder.ConfigureTestServices(services =>
                {
                    services.AddSingleton<IBankClient>(bankClient);
                }))
            .CreateClient();
    }

    [Fact]
    public async Task Post_authorized_payment_returns_201_with_location_and_authorized_status()
    {
        var bankClient = Substitute.For<IBankClient>();
        bankClient.ProcessPaymentAsync(Arg.Any<BankPaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-001" });

        var client = CreateClient(bankClient);
        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest());
        var body = await response.Content.ReadFromJsonAsync<PaymentResponse>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.NotNull(body);
        Assert.Equal(PaymentStatus.Authorized, body!.Status);
        Assert.Equal("8877", body.CardNumberLastFour);
        Assert.NotEqual(Guid.Empty, body.Id);
    }

    [Fact]
    public async Task Post_declined_payment_returns_201_with_declined_status()
    {
        var bankClient = Substitute.For<IBankClient>();
        bankClient.ProcessPaymentAsync(Arg.Any<BankPaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new BankPaymentResponse { Authorized = false });

        var client = CreateClient(bankClient);
        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest());
        var body = await response.Content.ReadFromJsonAsync<PaymentResponse>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal(PaymentStatus.Declined, body!.Status);
    }

    [Fact]
    public async Task Post_invalid_request_returns_400_without_calling_bank()
    {
        var bankClient = Substitute.For<IBankClient>();
        var client = CreateClient(bankClient);

        var invalidRequest = ValidRequest() with { CardNumber = "abc" };
        var response = await client.PostAsJsonAsync("/api/Payments", invalidRequest);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await bankClient.DidNotReceive().ProcessPaymentAsync(Arg.Any<BankPaymentRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Post_bank_unavailable_returns_502()
    {
        var bankClient = Substitute.For<IBankClient>();
        bankClient.ProcessPaymentAsync(Arg.Any<BankPaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns((BankPaymentResponse?)null);

        var client = CreateClient(bankClient);
        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest());

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task Get_existing_payment_returns_200_with_correct_fields()
    {
        var bankClient = Substitute.For<IBankClient>();
        bankClient.ProcessPaymentAsync(Arg.Any<BankPaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-002" });

        var client = CreateClient(bankClient);

        var postResponse = await client.PostAsJsonAsync("/api/Payments", ValidRequest());
        var created = await postResponse.Content.ReadFromJsonAsync<PaymentResponse>();

        var getResponse = await client.GetAsync($"/api/Payments/{created!.Id}");
        var body = await getResponse.Content.ReadFromJsonAsync<PaymentResponse>();

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        Assert.NotNull(body);
        Assert.Equal(created!.Id, body!.Id);
        Assert.Equal(PaymentStatus.Authorized, body.Status);
        Assert.Equal("8877", body.CardNumberLastFour);
        Assert.Equal("GBP", body.Currency);
        Assert.Equal(100, body.Amount);
    }

    [Fact]
    public async Task Get_unknown_payment_returns_404()
    {
        var client = CreateClient();
        var response = await client.GetAsync($"/api/Payments/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Post_response_does_not_expose_full_card_number()
    {
        var bankClient = Substitute.For<IBankClient>();
        bankClient.ProcessPaymentAsync(Arg.Any<BankPaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new BankPaymentResponse { Authorized = true });

        var client = CreateClient(bankClient);
        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest());
        var raw = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("2222405343248877", raw);
    }
}
