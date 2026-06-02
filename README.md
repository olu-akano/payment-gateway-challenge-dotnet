# Payment Gateway

An API-based payment gateway that lets a merchant process a card payment through an acquiring bank
(simulated) and retrieve the details of a previously made payment.

## Running

Prerequisites: .NET SDK and Docker.

```bash
# 1. Start the acquiring-bank simulator (Mountebank, on :8080)
docker-compose up -d

# 2. Run the API
dotnet run --project src/PaymentGateway.Api
# Swagger UI is served at /swagger in the Development environment.

# 3. Run the tests (no Docker required — the bank is mocked in tests)
dotnet test
```

The bank simulator URL is configured via `BankSimulator:BaseUrl` in `appsettings.json`.

## API

### `POST /api/Payments`

Processes a card payment.

```json
{
  "cardNumber": "2222405343248877",
  "expiryMonth": 4,
  "expiryYear": 2027,
  "currency": "GBP",
  "amount": 100,
  "cvv": "123"
}
```

| Result | Status | Notes |
|---|---|---|
| Authorized / Declined | `201 Created` | Payment persisted; `Location` header points at the `GET` route. Body carries `status`, `cardNumberLastFour`, expiry, currency, amount. |
| Rejected (validation failed) | `400 Bad Request` | Bank is never called; body lists the validation errors. |
| Bank unavailable | `502 Bad Gateway` | Payment not persisted; the merchant can safely retry. |

### `GET /api/Payments/{id}`

| Result | Status |
|---|---|
| Found | `200 OK` |
| Not found | `404 Not Found` |

## Design decisions

- **Layered, single project.** `Controller → PaymentService → (IBankClient, IPaymentsRepository)`. Each
  collaborator sits behind an interface so the service can be unit-tested in isolation and the bank
  swapped in integration tests. I deliberately avoided multi-project "Clean Architecture" scaffolding —
  the brief explicitly discourages over-engineering and the functional surface is small.
- **Validation with FluentValidation.** All field rules plus the cross-field expiry check live in
  `PaymentRequestValidator`. The service runs validation before calling the bank, so an invalid request
  becomes a `Rejected` outcome without any bank round-trip. The current clock is injected via
  `TimeProvider`, which keeps the expiry logic deterministic and unit-testable.
- **Status / HTTP mapping.** Authorized/Declined are payment outcomes from the bank and are persisted
  (`201`). Rejected is a gateway-side validation failure (`400`). A bank `503` — and, more generally, *any*
  failure to obtain a definitive authorization decision (unexpected status, timeout, connection error) — is
  surfaced as `502 Bad Gateway`: it is an upstream problem, not a client error or an internal bug, and it
  tells the merchant to retry. Genuinely unexpected exceptions are caught by a global
  `IExceptionHandler` and returned as RFC-7807 `ProblemDetails` (`500`).
- **PCI posture.** The **CVV is never stored** and the **full PAN is never persisted** — only the last four
  digits (kept as a string so leading zeros survive) are retained and returned. The bank's
  `authorization_code` is stored against the payment for reconciliation but is not returned, matching the
  brief's response schema.
- **Resilience.** The bank is called through a typed `HttpClient` (`IHttpClientFactory`) with a request
  timeout, so a hanging bank cannot hang the gateway.

## Testing strategy

- **Unit tests** cover the validator (every rule + deterministic expiry boundaries via a fake
  `TimeProvider`), the `PaymentService` orchestration (authorized / declined / rejected / bank-unavailable,
  expiry formatting, last-four masking including a leading-zero regression), and the `BankClient`'s
  status/exception handling against a stubbed `HttpMessageHandler`.
- **Integration tests** exercise the full HTTP stack via `WebApplicationFactory<Program>` with the bank
  client substituted, asserting status codes, the `Location` header, masking, and that the full PAN never
  appears in a response.

## Assumptions

- Supported currencies are `USD`, `GBP`, `EUR` (the brief asks for validation against no more than three).
- Storage is the provided in-memory repository (`ConcurrentDictionary`), per the brief.

## What I'd add for production

- **Idempotency keys** on `POST` to prevent double-charging when a client retries a request whose response
  was lost.
- **Durable, encrypted persistence** in place of the in-memory store.
- **Resilience policies** (retry with jitter, circuit breaker) on the bank client, e.g. via Polly.
- **Observability**: structured logs are in place; I'd add distributed tracing and metrics
  (latency, authorization/decline rates, bank error rates).
