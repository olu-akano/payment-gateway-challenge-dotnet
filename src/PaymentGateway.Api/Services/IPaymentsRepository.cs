using PaymentGateway.Api.Models;

namespace PaymentGateway.Api.Services;

public interface IPaymentsRepository
{
    void Add(PaymentRecord payment);
    PaymentRecord? Get(Guid id);
}
