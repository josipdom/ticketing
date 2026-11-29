namespace Payments.Api.Providers;

// The boundary to the payment provider (Stripe in production). The rest of the service never
// knows which provider is used.
public interface IPaymentProvider
{
    // idempotencyKey makes a retried call charge only once (Stripe supports the same header).
    Task<ChargeResult> ChargeAsync(
        decimal amount, string currency, string paymentMethod, string idempotencyKey, CancellationToken cancellationToken);

    Task<string> RefundAsync(string providerReference, decimal amount, string idempotencyKey, CancellationToken cancellationToken);
}

public sealed record ChargeResult(bool Succeeded, string? ProviderReference, string? FailureReason);
