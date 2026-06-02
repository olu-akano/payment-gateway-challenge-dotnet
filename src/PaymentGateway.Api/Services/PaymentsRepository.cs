using System.Collections.Concurrent;
using PaymentGateway.Api.Models;

namespace PaymentGateway.Api.Services;

public class PaymentsRepository : IPaymentsRepository
{
    private readonly ConcurrentDictionary<Guid, PaymentRecord> _payments = new();

    public void Add(PaymentRecord payment) => _payments.TryAdd(payment.Id, payment);

    public PaymentRecord? Get(Guid id) => _payments.GetValueOrDefault(id);
}
