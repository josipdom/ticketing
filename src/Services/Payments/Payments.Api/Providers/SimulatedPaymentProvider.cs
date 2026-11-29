namespace Payments.Api.Providers;

// Stands in for Stripe so the whole flow runs locally without an account.
// It understands Stripe's test payment method names, so switching providers does not change the client.
internal sealed class SimulatedPaymentProvider(ILogger<SimulatedPaymentProvider> logger) : IPaymentProvider
{
    public const string SuccessfulCard = "pm_card_visa";
    public const string DeclinedCard = "pm_card_chargeDeclined";

    public Task<ChargeResult> ChargeAsync(
        decimal amount, string currency, string paymentMethod, string idempotencyKey, CancellationToken cancellationToken)
    {
        logger.LogInformation("Simulated charge of {Amount} {Currency} with {PaymentMethod}", amount, currency, paymentMethod);

        var result = paymentMethod switch
        {
            SuccessfulCard => new ChargeResult(true, $"sim_ch_{idempotencyKey}", null),
            DeclinedCard => new ChargeResult(false, null, "Your card was declined."),
            _ => new ChargeResult(false, null, "Unknown payment method.")
        };

        return Task.FromResult(result);
    }

    public Task<string> RefundAsync(string providerReference, decimal amount, string idempotencyKey, CancellationToken cancellationToken)
    {
        logger.LogInformation("Simulated refund of {Amount} for {Reference}", amount, providerReference);
        return Task.FromResult($"sim_re_{idempotencyKey}");
    }
}
