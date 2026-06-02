using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PaymentGateway.Api.BankClient;
using PaymentGateway.Api.BankClient.Models;
using PaymentGateway.Api.Enums;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests.Unit;

public class PaymentServiceTests
{
    private readonly IValidator<PaymentRequest> _validator = Substitute.For<IValidator<PaymentRequest>>();
    private readonly IBankClient _bankClient = Substitute.For<IBankClient>();
    private readonly IPaymentsRepository _repository = Substitute.For<IPaymentsRepository>();
    private readonly PaymentService _sut;

    private static readonly PaymentRequest ValidRequest = new(
        CardNumber: "2222405343248877",
        ExpiryMonth: 12,
        ExpiryYear: DateTime.UtcNow.Year + 1,
        Currency: "GBP",
        Amount: 100,
        Cvv: "123"
    );

    public PaymentServiceTests()
    {
        _sut = new PaymentService(_validator, _bankClient, _repository, NullLogger<PaymentService>.Instance);
    }

    [Fact]
    public async Task ProcessPayment_authorized_by_bank_returns_authorized_result_and_stores_payment()
    {
        _validator.ValidateAsync(Arg.Any<PaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ValidationResult());
        _bankClient.ProcessPaymentAsync(Arg.Any<BankPaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new BankPaymentResponse { Authorized = true, AuthorizationCode = "abc-123" });

        var result = await _sut.ProcessPaymentAsync(ValidRequest);

        Assert.Equal(PaymentOutcome.Authorized, result.Outcome);
        Assert.NotNull(result.Payment);
        Assert.Equal(PaymentStatus.Authorized, result.Payment!.Status);
        Assert.Equal("8877", result.Payment.CardNumberLastFour);
        _repository.Received(1).Add(Arg.Is<PaymentRecord>(r =>
            r.Status == PaymentStatus.Authorized && r.AuthorizationCode == "abc-123"));
    }

    [Fact]
    public async Task ProcessPayment_declined_by_bank_returns_declined_result_and_stores_payment_without_auth_code()
    {
        _validator.ValidateAsync(Arg.Any<PaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ValidationResult());
        _bankClient.ProcessPaymentAsync(Arg.Any<BankPaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new BankPaymentResponse { Authorized = false });

        var result = await _sut.ProcessPaymentAsync(ValidRequest);

        Assert.Equal(PaymentOutcome.Declined, result.Outcome);
        Assert.NotNull(result.Payment);
        Assert.Equal(PaymentStatus.Declined, result.Payment!.Status);
        _repository.Received(1).Add(Arg.Is<PaymentRecord>(r =>
            r.Status == PaymentStatus.Declined && r.AuthorizationCode == null));
    }

    [Fact]
    public async Task ProcessPayment_preserves_leading_zeros_in_last_four()
    {
        _validator.ValidateAsync(Arg.Any<PaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ValidationResult());
        _bankClient.ProcessPaymentAsync(Arg.Any<BankPaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new BankPaymentResponse { Authorized = true });

        var request = ValidRequest with { CardNumber = "2222405343240042" };
        var result = await _sut.ProcessPaymentAsync(request);

        Assert.Equal("0042", result.Payment!.CardNumberLastFour);
    }

    [Fact]
    public async Task ProcessPayment_validation_failure_returns_rejected_and_does_not_call_bank()
    {
        var failures = new List<ValidationFailure>
        {
            new("CardNumber", "Card number is invalid.")
        };
        _validator.ValidateAsync(Arg.Any<PaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ValidationResult(failures));

        var result = await _sut.ProcessPaymentAsync(ValidRequest);

        Assert.Equal(PaymentOutcome.Rejected, result.Outcome);
        Assert.Contains("Card number is invalid.", result.Errors);
        await _bankClient.DidNotReceive().ProcessPaymentAsync(Arg.Any<BankPaymentRequest>(), Arg.Any<CancellationToken>());
        _repository.DidNotReceive().Add(Arg.Any<PaymentRecord>());
    }

    [Fact]
    public async Task ProcessPayment_bank_unavailable_returns_bank_unavailable_and_does_not_store()
    {
        _validator.ValidateAsync(Arg.Any<PaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ValidationResult());
        _bankClient.ProcessPaymentAsync(Arg.Any<BankPaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns((BankPaymentResponse?)null);

        var result = await _sut.ProcessPaymentAsync(ValidRequest);

        Assert.Equal(PaymentOutcome.BankUnavailable, result.Outcome);
        _repository.DidNotReceive().Add(Arg.Any<PaymentRecord>());
    }

    [Fact]
    public async Task ProcessPayment_sends_correct_expiry_date_format_to_bank()
    {
        _validator.ValidateAsync(Arg.Any<PaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ValidationResult());
        _bankClient.ProcessPaymentAsync(Arg.Any<BankPaymentRequest>(), Arg.Any<CancellationToken>())
            .Returns(new BankPaymentResponse { Authorized = true });

        var request = ValidRequest with { ExpiryMonth = 4, ExpiryYear = 2026 };
        await _sut.ProcessPaymentAsync(request);

        await _bankClient.Received(1).ProcessPaymentAsync(
            Arg.Is<BankPaymentRequest>(r => r.ExpiryDate == "04/2026"),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public void GetPayment_existing_id_returns_response_with_masked_card()
    {
        var id = Guid.NewGuid();
        _repository.Get(id).Returns(new PaymentRecord(id, PaymentStatus.Authorized, "8877", 12, 2026, "GBP", 100, "abc-123"));

        var response = _sut.GetPayment(id);

        Assert.NotNull(response);
        Assert.Equal("8877", response!.CardNumberLastFour);
        Assert.Equal(PaymentStatus.Authorized, response.Status);
    }

    [Fact]
    public void GetPayment_unknown_id_returns_null()
    {
        _repository.Get(Arg.Any<Guid>()).Returns((PaymentRecord?)null);

        var response = _sut.GetPayment(Guid.NewGuid());

        Assert.Null(response);
    }
}
