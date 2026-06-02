using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;

namespace PaymentGateway.Api.Services;

public interface IPaymentService
{
    Task<ProcessPaymentResult> ProcessPaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default);
    PaymentResponse? GetPayment(Guid id);
}
