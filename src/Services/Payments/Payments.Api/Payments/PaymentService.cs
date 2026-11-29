using Microsoft.EntityFrameworkCore;
using Payments.Api.Domain;
using Payments.Api.Persistence;
using Payments.Api.Providers;
using Ticketing.BuildingBlocks.Messaging;
using Ticketing.Contracts.Payments;

namespace Payments.Api.Payments;

public sealed record PaymentResponse(Guid Id, Guid OrderId, decimal Amount, string Currency, string Status, string? FailureReason)
{
    public static PaymentResponse From(Payment payment) =>
        new(payment.Id, payment.OrderId, payment.Amount, payment.Currency, payment.Status.ToString(), payment.FailureReason);
}

public sealed record ConfirmPaymentRequest(string PaymentMethod);

public sealed class PaymentService(
    PaymentsDbContext dbContext,
    IPaymentProvider provider,
    TimeProvider timeProvider,
    ILogger<PaymentService> logger)
{
    public async Task CreateForOrderAsync(Guid orderId, string userId, decimal amount, string currency, CancellationToken cancellationToken)
    {
        if (await dbContext.Payments.AnyAsync(p => p.OrderId == orderId, cancellationToken))
            return;

        dbContext.Payments.Add(Payment.Create(orderId, userId, amount, currency, timeProvider.GetUtcNow()));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<PaymentResponse> GetForOrderAsync(string userId, Guid orderId, CancellationToken cancellationToken)
    {
        var payment = await dbContext.Payments.AsNoTracking()
            .FirstOrDefaultAsync(p => p.OrderId == orderId && p.UserId == userId, cancellationToken)
            ?? throw new NotFoundException($"No payment for order {orderId} yet.");

        return PaymentResponse.From(payment);
    }

    // In production the browser confirms with Stripe directly and Stripe calls our webhook.
    // Here the API plays both parts, but the outcome travels the same way: as an integration event.
    public async Task<PaymentResponse> ConfirmAsync(
        string userId, Guid paymentId, ConfirmPaymentRequest request, CancellationToken cancellationToken)
    {
        var payment = await dbContext.Payments.FirstOrDefaultAsync(p => p.Id == paymentId && p.UserId == userId, cancellationToken)
            ?? throw new NotFoundException($"Payment {paymentId} was not found.");
        payment.EnsurePending();

        var result = await provider.ChargeAsync(
            payment.Amount, payment.Currency, request.PaymentMethod, payment.Id.ToString("N"), cancellationToken);
        var now = timeProvider.GetUtcNow();

        if (result.Succeeded)
        {
            payment.MarkSucceeded(result.ProviderReference!);
            dbContext.OutboxMessages.Add(OutboxMessage.From(new PaymentSucceeded(payment.Id, payment.OrderId, payment.Amount, now)));
        }
        else
        {
            payment.MarkFailed(result.FailureReason!);
            dbContext.OutboxMessages.Add(OutboxMessage.From(new PaymentFailed(payment.Id, payment.OrderId, result.FailureReason!, now)));
        }

        await SaveAsync(cancellationToken);
        return PaymentResponse.From(payment);
    }

    public async Task CancelForOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var payment = await dbContext.Payments.FirstOrDefaultAsync(p => p.OrderId == orderId, cancellationToken);
        if (payment?.Cancel() == true)
            await SaveAsync(cancellationToken);
    }

    public async Task RefundForOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var payment = await dbContext.Payments.FirstOrDefaultAsync(p => p.OrderId == orderId, cancellationToken)
            ?? throw new NotFoundException($"No payment for order {orderId}.");

        if (payment.Status == PaymentStatus.Refunded)
            return;

        await provider.RefundAsync(payment.ProviderReference!, payment.Amount, $"refund_{payment.Id:N}", cancellationToken);
        payment.MarkRefunded();
        dbContext.OutboxMessages.Add(OutboxMessage.From(
            new PaymentRefunded(payment.Id, payment.OrderId, payment.Amount, timeProvider.GetUtcNow())));

        await SaveAsync(cancellationToken);
        logger.LogInformation("Refunded payment {PaymentId} for order {OrderId}", payment.Id, orderId);
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException();
        }
    }
}
