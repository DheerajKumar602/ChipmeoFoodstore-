using FoodstoreApi.Core.Constants;
using FoodstoreApi.Core.Entities;
using FoodstoreApi.Usecase.DTOs.Payment;
using FoodstoreApi.Usecase.DTOs.PublicOrdering;
using FoodstoreApi.Usecase.Interfaces;
using FoodstoreApi.Usecase.Services;
using FoodstoreApi.Web.ApiResponse;
using FoodstoreApi.Web.Middleware;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace FoodstoreApi.Web.Controllers;

[ApiController]
[AllowAnonymous]
[EnableRateLimiting("GlobalPolicy")]
[Route("api/public-ordering/{organizationSlug}/{branchCode}")]
public sealed class PublicOrderingController(
    IOrganizationRepository organizations, ISourceRepository sources, IMenuItemService menu,
    IComboService combos, IAddonService addons, IOrderService orders, IPaymentService payments) : ControllerBase
{
    [HttpGet("context")]
    public async Task<IActionResult> GetContext(string organizationSlug, string branchCode, [FromQuery] string entryToken, CancellationToken ct)
    {
        var entry = await ResolveEntryAsync(organizationSlug, branchCode, entryToken, ct);
        if (entry is null) return ApiResult.NotFound("Ordering is unavailable for this link.");
        var (branch, source, channel) = entry.Value;
        var fulfillment = channel == PublicOrderChannel.TableQr
            ? new[] { PublicOrderFulfillment.TableService }
            : new[] { PublicOrderFulfillment.CounterEatIn, PublicOrderFulfillment.Takeaway };
        var result = new PublicOrderingContextDto(
            branch.Organization.Name, branch.Name, branch.Address, branch.Organization.CurrencyCode,
            channel, source?.Name, branch.PublicOrderingDigitalPaymentEnabled,
            branch.PublicOrderingCounterPaymentEnabled, branch.PublicOrderingExpiryMinutes, fulfillment,
            (await menu.GetAllAsync(ct)).Where(item => item.IsActive == true).ToList(),
            (await combos.GetAllAsync(ct)).Where(item => item.IsActive).ToList(),
            (await addons.GetAllAsync(ct)).Where(item => item.IsActive).ToList());
        return ApiResult.Success(result);
    }

    [HttpPost("orders")]
    public async Task<IActionResult> Create(string organizationSlug, string branchCode, [FromQuery] string entryToken,
        [FromBody] CreatePublicOrderDto dto, CancellationToken ct)
    {
        var entry = await ResolveEntryAsync(organizationSlug, branchCode, entryToken, ct);
        if (entry is null) return ApiResult.NotFound("Ordering is unavailable for this link.");
        var (branch, source, channel) = entry.Value;
        if (channel == PublicOrderChannel.TableQr && dto.FulfillmentType != PublicOrderFulfillment.TableService)
            return ApiResult.BadRequest("Table QR orders must use table service.");
        if (channel == PublicOrderChannel.Kiosk && dto.FulfillmentType == PublicOrderFulfillment.TableService)
            return ApiResult.BadRequest("Kiosk dine-in orders are collected by order code.");
        if (dto.PaymentSelection == PublicOrderPaymentSelection.Digital && !branch.PublicOrderingDigitalPaymentEnabled ||
            dto.PaymentSelection == PublicOrderPaymentSelection.PayAtCounter && !branch.PublicOrderingCounterPaymentEnabled)
            return ApiResult.BadRequest("The selected payment method is unavailable.");
        var key = Request.Headers["Idempotency-Key"].ToString();
        try
        {
            var customerId = Guid.TryParse(User.FindFirstValue("CustomerId"), out var parsedCustomerId) ? parsedCustomerId : (Guid?)null;
            return ApiResult.Success(await orders.CreatePublicAsync(dto, branch.Id, source?.Id, channel, key,
                branch.Organization.CurrencyCode, branch.PublicOrderingExpiryMinutes, customerId, ct));
        }
        catch (InvalidOperationException exception) { return ApiResult.BadRequest(exception.Message); }
    }

    [HttpGet("orders/{orderCode}")]
    public async Task<IActionResult> Status(string organizationSlug, string branchCode, string orderCode, CancellationToken ct)
    {
        var branch = await ResolveBranchAsync(organizationSlug, branchCode, ct);
        if (branch is null) return ApiResult.NotFound();
        var result = await orders.GetPublicStatusAsync(orderCode, Request.Headers["X-Order-Token"].ToString(), branch.Id, ct);
        return result is null ? ApiResult.NotFound() : ApiResult.Success(result);
    }

    [HttpPost("orders/{orderCode}/payment-intents")]
    public async Task<IActionResult> CreatePayment(string organizationSlug, string branchCode, string orderCode, CancellationToken ct)
    {
        var branch = await ResolveBranchAsync(organizationSlug, branchCode, ct);
        if (branch is null || !branch.PublicOrderingDigitalPaymentEnabled) return ApiResult.NotFound();
        var token = Request.Headers["X-Order-Token"].ToString();
        var status = await orders.GetPublicStatusAsync(orderCode, token, branch.Id, ct);
        if (status is null || status.Status != OrderStatus.Pending || status.PaymentSelection != PublicOrderPaymentSelection.Digital)
            return ApiResult.NotFound();
        try
        {
            var key = Request.Headers["Idempotency-Key"].ToString();
            var intent = await payments.CreateIntentAsync(new CreatePaymentIntentDto(status.Id, status.GuestPhone, status.GuestName), key, ct);
            return ApiResult.Success(new PublicPaymentIntentDto(intent, orderCode));
        }
        catch (Exception exception) { return ApiResult.BadRequest(exception.Message); }
    }

    private async Task<(Branch Branch, Source? Source, string Channel)?> ResolveEntryAsync(string organizationSlug, string branchCode, string entryToken, CancellationToken ct)
    {
        var branch = await ResolveBranchAsync(organizationSlug, branchCode, ct);
        if (branch is null || string.IsNullOrWhiteSpace(entryToken)) return null;
        var hash = OrderService.HashToken(entryToken);
        if (branch.PublicOrderingKioskTokenHash == hash) return (branch, null, PublicOrderChannel.Kiosk);
        var source = await sources.GetPublicOrderingSourceAsync(branch.Id, hash, ct);
        return source is null ? null : (branch, source, PublicOrderChannel.TableQr);
    }

    private async Task<Branch?> ResolveBranchAsync(string organizationSlug, string branchCode, CancellationToken ct)
    {
        var branch = await organizations.GetPublicOrderingBranchAsync(organizationSlug, branchCode, ct);
        if (branch is null || !branch.IsActive || !branch.Organization.IsActive || !branch.PublicOrderingEnabled) return null;
        HttpContext.Items[TenantBranchSelectionMiddleware.BranchItem] = branch.Id;
        HttpContext.Items[TenantBranchSelectionMiddleware.OrganizationItem] = branch.OrganizationId;
        return branch;
    }
}
