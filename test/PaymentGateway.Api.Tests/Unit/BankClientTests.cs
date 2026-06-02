using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using PaymentGateway.Api.BankClient.Models;

namespace PaymentGateway.Api.Tests.Unit;

public class BankClientTests
{
    private static readonly BankPaymentRequest Request = new()
    {
        CardNumber = "2222405343248877",
        ExpiryDate = "04/2026",
        Currency = "GBP",
        Amount = 100,
        Cvv = "123"
    };

    private static PaymentGateway.Api.BankClient.BankClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var httpClient = new HttpClient(new StubHttpMessageHandler(responder))
        {
            BaseAddress = new Uri("http://bank.test")
        };
        return new PaymentGateway.Api.BankClient.BankClient(httpClient, NullLogger<PaymentGateway.Api.BankClient.BankClient>.Instance);
    }

    [Fact]
    public async Task Returns_parsed_response_on_authorized_200()
    {
        var sut = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { authorized = true, authorization_code = "auth-xyz" })
        });

        var response = await sut.ProcessPaymentAsync(Request);

        Assert.NotNull(response);
        Assert.True(response!.Authorized);
        Assert.Equal("auth-xyz", response.AuthorizationCode);
    }

    [Fact]
    public async Task Returns_null_on_503()
    {
        var sut = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        var response = await sut.ProcessPaymentAsync(Request);

        Assert.Null(response);
    }

    [Fact]
    public async Task Returns_null_on_500()
    {
        var sut = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var response = await sut.ProcessPaymentAsync(Request);

        Assert.Null(response);
    }

    [Fact]
    public async Task Returns_null_when_bank_is_unreachable()
    {
        var sut = CreateClient(_ => throw new HttpRequestException("connection refused"));

        var response = await sut.ProcessPaymentAsync(Request);

        Assert.Null(response);
    }

    [Fact]
    public async Task Rethrows_when_caller_cancels()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var sut = CreateClient(_ => throw new OperationCanceledException());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => sut.ProcessPaymentAsync(Request, cts.Token));
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(responder(request));
        }
    }
}
