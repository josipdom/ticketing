using Booking.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ticketing.BuildingBlocks.Auth;

namespace Booking.Api.Controllers;

[ApiController]
[Route("orders")]
[Authorize]
public sealed class OrdersController(OrderService orderService) : ControllerBase
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";

    // A retried request (double click, network timeout) with the same key returns the same order
    // instead of creating a second one.
    [HttpPost]
    public async Task<ActionResult<OrderResponse>> Place(
        PlaceOrderRequest request,
        [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > OrderService.MaxIdempotencyKeyLength)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [IdempotencyKeyHeader] = [$"The {IdempotencyKeyHeader} header is required (at most {OrderService.MaxIdempotencyKeyLength} characters)."]
            }));
        }

        var result = await orderService.PlaceOrderAsync(User.GetUserId(), request, idempotencyKey, cancellationToken);
        return result.Created ? Created($"orders/{result.Order.Id}", result.Order) : Ok(result.Order);
    }

    [HttpGet]
    public Task<IReadOnlyList<OrderResponse>> GetMine(CancellationToken cancellationToken) =>
        orderService.GetOrdersAsync(User.GetUserId(), cancellationToken);

    [HttpGet("{orderId:guid}")]
    public Task<OrderResponse> Get(Guid orderId, CancellationToken cancellationToken) =>
        orderService.GetOrderAsync(User.GetUserId(), orderId, cancellationToken);
}
