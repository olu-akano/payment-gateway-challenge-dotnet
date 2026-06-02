using Microsoft.AspNetCore.Mvc;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpPost]
    public async Task<IActionResult> CreatePayment([FromBody] PaymentRequest request, CancellationToken cancellationToken)
    {
        var result = await _paymentService.ProcessPaymentAsync(request, cancellationToken);

        return result.Outcome switch
        {
            PaymentOutcome.Authorized or PaymentOutcome.Declined =>
                CreatedAtAction(nameof(GetPayment), new { id = result.Payment!.Id }, result.Payment),
            PaymentOutcome.Rejected => BadRequest(new { errors = result.Errors }),
            PaymentOutcome.BankUnavailable => StatusCode(StatusCodes.Status502BadGateway,
                new { error = "The acquiring bank is currently unavailable. Please retry." }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpGet("{id:guid}")]
    public IActionResult GetPayment(Guid id)
    {
        var payment = _paymentService.GetPayment(id);
        return payment is null ? NotFound() : Ok(payment);
    }
}
