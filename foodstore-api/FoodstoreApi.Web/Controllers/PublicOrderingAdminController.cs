using System.Security.Cryptography;
using FoodstoreApi.Usecase.DTOs.PublicOrdering;
using FoodstoreApi.Usecase.Interfaces;
using FoodstoreApi.Usecase.Services;
using FoodstoreApi.Web.ApiResponse;
using FoodstoreApi.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FoodstoreApi.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/admin/public-ordering")]
public sealed class PublicOrderingAdminController(
    ITenantContext tenant, ITenantAccessService tenantAccess, IOrganizationRepository organizations,
    ISourceRepository sources) : ControllerBase
{
    [HttpGet("settings")]
    [RequirePermission("organization.view")]
    public async Task<IActionResult> GetSettings(CancellationToken ct)
    {
        var branch = await GetBranchAsync(ct);
        return branch is null ? ApiResult.NotFound("Select a branch first.") : ApiResult.Success(Map(branch));
    }

    [HttpPut("settings")]
    [RequirePermission("organization.manage")]
    public async Task<IActionResult> UpdateSettings(UpdatePublicOrderingSettingsDto request, CancellationToken ct)
    {
        var branch = await GetBranchAsync(ct);
        if (branch is null) return ApiResult.NotFound("Select a branch first.");
        if (request.ExpiryMinutes is < 5 or > 60) return ApiResult.BadRequest("Expiry must be between 5 and 60 minutes.");
        if (request.Enabled && !request.DigitalPaymentEnabled && !request.CounterPaymentEnabled)
            return ApiResult.BadRequest("Enable at least one payment method.");
        branch.PublicOrderingEnabled = request.Enabled;
        branch.PublicOrderingDigitalPaymentEnabled = request.DigitalPaymentEnabled;
        branch.PublicOrderingCounterPaymentEnabled = request.CounterPaymentEnabled;
        branch.PublicOrderingExpiryMinutes = request.ExpiryMinutes;
        await organizations.UpdateBranchAsync(branch, ct);
        return ApiResult.Success(Map(branch));
    }

    [HttpPost("kiosk-token")]
    [RequirePermission("organization.manage")]
    public async Task<IActionResult> RotateKioskToken(CancellationToken ct)
    {
        var branch = await GetBranchAsync(ct);
        if (branch is null) return ApiResult.NotFound("Select a branch first.");
        var organization = await organizations.GetByIdAsync(branch.OrganizationId, ct);
        if (organization is null) return ApiResult.NotFound();
        var token = CreateToken();
        branch.PublicOrderingKioskTokenHash = OrderService.HashToken(token);
        await organizations.UpdateBranchAsync(branch, ct);
        return ApiResult.Success(new PublicOrderingTokenDto(token, $"/order/{organization.Slug}/{branch.Code}?entry={token}"));
    }

    [HttpPost("sources/{sourceId:guid}/token")]
    [RequirePermission("source.update")]
    public async Task<IActionResult> RotateSourceToken(Guid sourceId, CancellationToken ct)
    {
        var branch = await GetBranchAsync(ct);
        if (branch is null) return ApiResult.NotFound("Select a branch first.");
        var source = await sources.GetByIdAsync(sourceId, ct);
        if (source is null || source.BranchId != branch.Id) return ApiResult.NotFound();
        var organization = await organizations.GetByIdAsync(branch.OrganizationId, ct);
        if (organization is null) return ApiResult.NotFound();
        var token = CreateToken();
        source.PublicOrderingTokenHash = OrderService.HashToken(token);
        source.PublicOrderingTokenRotatedAt = DateTime.UtcNow;
        await sources.UpdateAsync(source, ct);
        return ApiResult.Success(new PublicOrderingTokenDto(token, $"/order/{organization.Slug}/{branch.Code}?entry={token}"));
    }

    private async Task<FoodstoreApi.Core.Entities.Branch?> GetBranchAsync(CancellationToken ct)
    {
        if (!tenant.BranchId.HasValue || !await tenantAccess.CanAccessBranchAsync(tenant.BranchId.Value, ct)) return null;
        return await organizations.GetBranchByIdAsync(tenant.BranchId.Value, ct);
    }

    private static PublicOrderingSettingsDto Map(FoodstoreApi.Core.Entities.Branch branch) =>
        new(branch.Id, branch.PublicOrderingEnabled, branch.PublicOrderingDigitalPaymentEnabled,
            branch.PublicOrderingCounterPaymentEnabled, branch.PublicOrderingExpiryMinutes,
            !string.IsNullOrWhiteSpace(branch.PublicOrderingKioskTokenHash));

    private static string CreateToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
}
