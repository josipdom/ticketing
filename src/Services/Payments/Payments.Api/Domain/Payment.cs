namespace Payments.Api.Domain;

public sealed class Payment
{
    private Payment() { }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public string UserId { get; private set; } = null!;
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = null!;
    public PaymentStatus Status { get; private set; }
    public string? ProviderReference { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public uint Version { get; private set; }

    public static Payment Create(Guid orderId, string userId, decimal amount, string currency, DateTimeOffset now)
    {
        if (amount <= 0)
            throw new PaymentRuleException("The amount must be greater than zero.");

        return new Payment
        {
            Id = Guid.CreateVersion7(now),
            OrderId = orderId,
            UserId = userId,
            Amount = amount,
            Currency = currency,
            Status = PaymentStatus.Pending,
            CreatedAt = now
        };
    }

    public void EnsurePending()
    {
        if (Status != PaymentStatus.Pending)
            throw new PaymentRuleException($"The payment is already {Status.ToString().ToLowerInvariant()}.");
    }

    public void MarkSucceeded(string providerReference)
    {
        EnsurePending();
        Status = PaymentStatus.Succeeded;
        ProviderReference = providerReference;
    }

    public void MarkFailed(string reason)
    {
        EnsurePending();
        Status = PaymentStatus.Failed;
        FailureReason = reason;
    }

    // The order expired before the customer paid; a later confirmation must be refused.
    public bool Cancel()
    {
        if (Status != PaymentStatus.Pending)
            return false;

        Status = PaymentStatus.Cancelled;
        return true;
    }

    public void MarkRefunded()
    {
        if (Status != PaymentStatus.Succeeded)
            throw new PaymentRuleException("Only a successful payment can be refunded.");

        Status = PaymentStatus.Refunded;
    }
}

public enum PaymentStatus
{
    Pending,
    Succeeded,
    Failed,
    Cancelled,
    Refunded
}

public sealed class PaymentRuleException(string message) : Exception(message);

public sealed class NotFoundException(string message) : Exception(message);

public sealed class ConcurrencyConflictException() : Exception("The payment was changed by another request.");
