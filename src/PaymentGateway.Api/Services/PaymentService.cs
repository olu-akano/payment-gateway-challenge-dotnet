using FluentValidation;
using PaymentGateway.Api.BankClient;
using PaymentGateway.Api.BankClient.Models;
using PaymentGateway.Api.Enums;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;

namespace PaymentGateway.Api.Services;

public class PaymentService : IPaymentService
{
    private readonly IValidator<PaymentRequest> _validator;
    private readonly IBankClient _bankClient;
    private readonly IPaymentsRepository _repository;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        IValidator<PaymentRequest> validator,
        IBankClient bankClient,
        IPaymentsRepository repository,
        ILogger<PaymentService> logger)
    {
        _validator = validator;
        _bankClient = bankClient;
        _repository = repository;
        _logger = logger;
    }

    public async Task<ProcessPaymentResult> ProcessPaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            _logger.LogInformation("Payment rejected with {ErrorCount} validation error(s)", validation.Errors.Count);
            return ProcessPaymentResult.Rejected(validation.Errors.Select(e => e.ErrorMessage));
        }

        var bankRequest = new BankPaymentRequest
        {
            CardNumber = request.CardNumber,
            ExpiryDate = $"{request.ExpiryMonth:D2}/{request.ExpiryYear}",
            Currency = request.Currency,
            Amount = request.Amount,
            Cvv = request.Cvv
        };

        var bankResponse = await _bankClient.ProcessPaymentAsync(bankRequest, cancellationToken);
        if (bankResponse is null)
        {
            _logger.LogWarning("Payment could not be processed: the acquiring bank was unavailable");
            return ProcessPaymentResult.BankUnavailable();
        }

        var status = bankResponse.Authorized ? PaymentStatus.Authorized : PaymentStatus.Declined;
        var id = Guid.NewGuid();
        var lastFour = request.CardNumber[^4..];

        var record = new PaymentRecord(
            id,
            status,
            lastFour,
            request.ExpiryMonth,
            request.ExpiryYear,
            request.Currency,
            request.Amount,
            bankResponse.Authorized ? bankResponse.AuthorizationCode : null);
        _repository.Add(record);

        _logger.LogInformation("Payment {PaymentId} processed with status {Status}", id, status);

        var response = new PaymentResponse(id, status, lastFour, request.ExpiryMonth, request.ExpiryYear, request.Currency, request.Amount);

        return bankResponse.Authorized
            ? ProcessPaymentResult.Authorized(response)
            : ProcessPaymentResult.Declined(response);
    }

    public PaymentResponse? GetPayment(Guid id)
    {
        var record = _repository.Get(id);
        if (record is null) return null;

        return new PaymentResponse(
            record.Id,
            record.Status,
            record.CardNumberLastFour,
            record.ExpiryMonth,
            record.ExpiryYear,
            record.Currency,
            record.Amount);
    }
}
