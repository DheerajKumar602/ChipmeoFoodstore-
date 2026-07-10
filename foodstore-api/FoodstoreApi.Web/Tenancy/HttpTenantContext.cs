using System.Security.Claims;
using FoodstoreApi.Usecase.Interfaces;
using FoodstoreApi.Usecase.Utils;
using FoodstoreApi.Web.Middleware;

namespace FoodstoreApi.Web.Tenancy;

public sealed class HttpTenantContext(IHttpContextAccessor httpContextAccessor) : ITenantContext
{
    private readonly HttpContext? _context = httpContextAccessor.HttpContext;
    private readonly ClaimsPrincipal? _user = httpContextAccessor.HttpContext?.User;

    public Guid? BranchId => _context?.Items[TenantBranchSelectionMiddleware.BranchItem] is Guid selectedBranch
        ? selectedBranch
        : Guid.TryParse(_user?.FindFirst("branch_id")?.Value, out var branchId)
        ? branchId
        : null;

    public Guid? OrganizationId => _context?.Items[TenantBranchSelectionMiddleware.OrganizationItem] is Guid selectedOrganization
        ? selectedOrganization
        : Guid.TryParse(_user?.FindFirst("organization_id")?.Value, out var organizationId)
        ? organizationId
        : null;

    public bool IsOrganizationOwner => string.Equals(_user?.FindFirst("organization_role")?.Value, "owner", StringComparison.OrdinalIgnoreCase);

    public bool IsPlatformOperator => bool.TryParse(_user?.FindFirst("is_platform_operator")?.Value, out var isPlatformOperator)
        && isPlatformOperator;

    // Work performed outside an HTTP request (migrations, seeders, and trusted workers) is platform-owned.
    public bool IsSystem => _user is null;

    // A selected branch always defines the request scope, including for platform
    // operators. Platform access is unscoped only when no branch was selected.
    public string CacheScope => BranchId.HasValue
        ? TenantCacheScopes.Branch(BranchId.Value)
        : IsSystem
            ? TenantCacheScopes.System
            : IsPlatformOperator
                ? TenantCacheScopes.Platform
                : TenantCacheScopes.Unscoped;
}
