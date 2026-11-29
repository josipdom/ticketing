using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Payments.Api.Payments;
using Ticketing.BuildingBlocks.Auth;

namespace Payments.Api.Controllers;

[ApiController]
[Route("payments")]
[Authorize]
public sealed class PaymentsController(PaymentService payments) : ControllerBase
{
    // The payment is created asynchronously after the order, so the client polls until it exists.
    [HttpGet("by-order/{orderId:guid}")]
    public Task<PaymentResponse> GetForOrder(Guid orderId, CancellationToken cancellationToken) =>
        payments.GetForOrderAsync(User.GetUserId(), orderId, cancellationToken);

    [HttpPost("{paymentId:guid}/confirm")]
    public Task<PaymentResponse> Confirm(Guid paymentId, ConfirmPaymentRequest request, CancellationToken cancellationToken) =>
        payments.ConfirmAsync(User.GetUserId(), paymentId, request, cancellationToken);
}
