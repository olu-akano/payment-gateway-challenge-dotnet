using FluentValidation.TestHelper;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Validators;

namespace PaymentGateway.Api.Tests.Unit;

public class PaymentRequestValidatorTests
{
    private readonly PaymentRequestValidator _validator = new(TimeProvider.System);

    private static PaymentRequest ValidRequest() => new(
        CardNumber: "2222405343248877",
        ExpiryMonth: 1,
        ExpiryYear: DateTime.UtcNow.Year + 1,
        Currency: "GBP",
        Amount: 100,
        Cvv: "123"
    );

    [Fact]
    public void Valid_request_passes_validation()
    {
        var result = _validator.TestValidate(ValidRequest());
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("123456789012345678901")]
    public void CardNumber_invalid_length_fails(string cardNumber)
    {
        var result = _validator.TestValidate(ValidRequest() with { CardNumber = cardNumber });
        result.ShouldHaveValidationErrorFor(x => x.CardNumber);
    }

    [Fact]
    public void CardNumber_non_numeric_fails()
    {
        var result = _validator.TestValidate(ValidRequest() with { CardNumber = "22224053432488ab" });
        result.ShouldHaveValidationErrorFor(x => x.CardNumber);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(-1)]
    public void ExpiryMonth_out_of_range_fails(int month)
    {
        var result = _validator.TestValidate(ValidRequest() with { ExpiryMonth = month });
        result.ShouldHaveValidationErrorFor(x => x.ExpiryMonth);
    }

    [Fact]
    public void ExpiryYear_in_past_fails()
    {
        var result = _validator.TestValidate(ValidRequest() with { ExpiryYear = 2020 });
        result.ShouldHaveValidationErrorFor(x => x.ExpiryYear);
    }

    [Theory]
    [InlineData("US")]
    [InlineData("USDX")]
    [InlineData("JPY")]
    [InlineData("")]
    public void Currency_invalid_fails(string currency)
    {
        var result = _validator.TestValidate(ValidRequest() with { Currency = currency });
        result.ShouldHaveValidationErrorFor(x => x.Currency);
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("GBP")]
    [InlineData("EUR")]
    public void Currency_supported_values_pass(string currency)
    {
        var result = _validator.TestValidate(ValidRequest() with { Currency = currency });
        result.ShouldNotHaveValidationErrorFor(x => x.Currency);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Amount_not_positive_fails(int amount)
    {
        var result = _validator.TestValidate(ValidRequest() with { Amount = amount });
        result.ShouldHaveValidationErrorFor(x => x.Amount);
    }

    [Theory]
    [InlineData("12")]
    [InlineData("12345")]
    [InlineData("")]
    public void Cvv_invalid_length_fails(string cvv)
    {
        var result = _validator.TestValidate(ValidRequest() with { Cvv = cvv });
        result.ShouldHaveValidationErrorFor(x => x.Cvv);
    }

    [Fact]
    public void Cvv_non_numeric_fails()
    {
        var result = _validator.TestValidate(ValidRequest() with { Cvv = "12a" });
        result.ShouldHaveValidationErrorFor(x => x.Cvv);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("1234")]
    public void Cvv_valid_length_passes(string cvv)
    {
        var result = _validator.TestValidate(ValidRequest() with { Cvv = cvv });
        result.ShouldNotHaveValidationErrorFor(x => x.Cvv);
    }

    // Deterministic expiry boundary checks using a fixed clock at 2026-05-29.
    private static readonly PaymentRequestValidator FixedClockValidator =
        new(new FixedTimeProvider(new DateTimeOffset(2026, 5, 29, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public void Card_expiring_this_month_is_valid()
    {
        var result = FixedClockValidator.TestValidate(ValidRequest() with { ExpiryMonth = 5, ExpiryYear = 2026 });
        result.ShouldNotHaveValidationErrorFor("Expiry");
    }

    [Fact]
    public void Card_expired_last_month_fails()
    {
        var result = FixedClockValidator.TestValidate(ValidRequest() with { ExpiryMonth = 4, ExpiryYear = 2026 });
        result.ShouldHaveValidationErrorFor("Expiry");
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
