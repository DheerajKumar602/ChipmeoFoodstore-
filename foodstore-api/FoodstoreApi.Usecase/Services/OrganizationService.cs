using FoodstoreApi.Core.Entities;
using FoodstoreApi.Core.Entities.Identity;
using FoodstoreApi.Core.Constants;
using FoodstoreApi.Usecase.DTOs.Organization;
using FoodstoreApi.Usecase.Interfaces;
using FoodstoreApi.Usecase.Utils;
using Microsoft.AspNetCore.Identity;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FoodstoreApi.Usecase.Services;

public class OrganizationService(
    IOrganizationRepository repository,
    IEmployeeRepository employeeRepository,
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    ITransactionManager transactionManager) : IOrganizationService
{
    public async Task<IReadOnlyList<OrganizationDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
        (await repository.GetAllAsync(cancellationToken)).Select(Map).ToList();

    public async Task<OrganizationDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var organization = await repository.GetByIdAsync(id, cancellationToken);
        return organization is null ? null : Map(organization);
    }

    public async Task<OrganizationDto> CreateAsync(CreateOrganizationRequest request, CancellationToken cancellationToken = default)
    {
        ValidateNameAndCode(request.Name, request.Slug, request.PrimaryBranchName, request.PrimaryBranchCode);
        ValidateBranchSettings(request.OpeningHoursJson, request.TaxSettingsJson, request.KitchenRouting);
        var slug = request.Slug.Trim().ToLowerInvariant();
        if (await repository.SlugExistsAsync(slug, cancellationToken))
            throw new InvalidOperationException("Organization slug already exists.");
        if (request.OwnerUserId.HasValue && !await repository.UserExistsAsync(request.OwnerUserId.Value, cancellationToken))
            throw new InvalidOperationException("Owner user does not exist.");

        var organization = new Organization
        {
            Id = Guid.NewGuid(), Name = request.Name.Trim(), Slug = slug,
            LegalName = request.LegalName?.Trim(), TaxId = request.TaxId?.Trim()
        };
        organization.Branches.Add(new Branch
        {
            Id = Guid.NewGuid(), Name = request.PrimaryBranchName.Trim(), Code = request.PrimaryBranchCode.Trim().ToUpperInvariant(),
            Address = request.Address?.Trim(), City = request.City?.Trim(), Phone = request.Phone?.Trim(),
            OpeningHoursJson = request.OpeningHoursJson?.Trim(), TaxSettingsJson = request.TaxSettingsJson?.Trim(),
            KitchenRouting = request.KitchenRouting?.Trim()
        });
        if (request.OwnerUserId.HasValue)
        {
            organization.Memberships.Add(new OrganizationMembership
            {
                Id = Guid.NewGuid(), UserId = request.OwnerUserId.Value, Role = "owner"
            });
        }

        return Map(await repository.CreateAsync(organization, cancellationToken));
    }

    public async Task<OrganizationOnboardingResponse> OnboardAsync(OnboardOrganizationRequest request, CancellationToken cancellationToken = default)
    {
        ValidateNameAndCode(request.Name, request.Slug, request.PrimaryBranchName, request.PrimaryBranchCode);
        ValidateBranchSettings(request.OpeningHoursJson, request.TaxSettingsJson, request.KitchenRouting);
        if (string.IsNullOrWhiteSpace(request.OwnerFullName) || string.IsNullOrWhiteSpace(request.OwnerUsername) || string.IsNullOrWhiteSpace(request.OwnerPassword))
            throw new InvalidOperationException("Owner name, username, and password are required.");

        var slug = request.Slug.Trim().ToLowerInvariant();
        var username = UsernameHelper.Normalize(request.OwnerUsername);
        if (await repository.SlugExistsAsync(slug, cancellationToken))
            throw new InvalidOperationException("Organization slug already exists.");
        if (await userManager.FindByNameAsync(username) is not null)
            throw new InvalidOperationException("Username already exists.");

        var companyAdminRole = await EnsureCompanyAdminRoleAsync(cancellationToken);

        return await transactionManager.ExecuteAsync(async ct =>
        {
            var organization = new Organization
            {
                Id = Guid.NewGuid(), Name = request.Name.Trim(), Slug = slug,
                LegalName = request.LegalName?.Trim(), TaxId = request.TaxId?.Trim()
            };
            var branch = new Branch
            {
                Id = Guid.NewGuid(), Name = request.PrimaryBranchName.Trim(), Code = request.PrimaryBranchCode.Trim().ToUpperInvariant(),
                Address = request.Address?.Trim(), City = request.City?.Trim(), Phone = request.Phone?.Trim(),
                OpeningHoursJson = request.OpeningHoursJson?.Trim(), TaxSettingsJson = request.TaxSettingsJson?.Trim(),
                KitchenRouting = request.KitchenRouting?.Trim()
            };
            organization.Branches.Add(branch);
            await repository.CreateAsync(organization, ct);

            var owner = new ApplicationUser
            {
                UserName = username, Email = request.OwnerEmail?.Trim() ?? string.Empty,
                Name = request.OwnerFullName.Trim()
            };
            var userResult = await userManager.CreateAsync(owner, request.OwnerPassword);
            if (!userResult.Succeeded)
                throw new InvalidOperationException(string.Join("; ", userResult.Errors.Select(error => error.Description)));

            var employee = await employeeRepository.CreateAsync(new Employee
            {
                Id = Guid.NewGuid(), UserId = owner.Id, EmployeeCode = $"EMP-{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
                RoleId = companyAdminRole.Id, BranchId = branch.Id, Phone = request.OwnerPhone?.Trim(), Status = 1
            }, ct);
            await repository.EnsureMembershipAsync(owner.Id, organization.Id, "owner", ct);
            return new OrganizationOnboardingResponse(Map(organization), employee.Id, username, "/login");
        }, cancellationToken);
    }

    public async Task<BranchDto?> UpdateBranchAsync(Guid organizationId, Guid branchId, UpdateBranchRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new InvalidOperationException("Branch name is required.");
        ValidateBranchSettings(request.OpeningHoursJson, request.TaxSettingsJson, request.KitchenRouting);

        var branch = await repository.GetBranchByIdAsync(branchId, cancellationToken);
        if (branch is null || branch.OrganizationId != organizationId)
            return null;

        branch.Name = request.Name.Trim();
        branch.Address = request.Address?.Trim();
        branch.City = request.City?.Trim();
        branch.Phone = request.Phone?.Trim();
        branch.OpeningHoursJson = request.OpeningHoursJson?.Trim();
        branch.TaxSettingsJson = request.TaxSettingsJson?.Trim();
        branch.KitchenRouting = request.KitchenRouting?.Trim();
        branch.IsActive = request.IsActive;
        return Map(await repository.UpdateBranchAsync(branch, cancellationToken));
    }

    public async Task<BranchDto?> AddBranchAsync(Guid organizationId, CreateBranchRequest request, CancellationToken cancellationToken = default)
    {
        ValidateNameAndCode(request.Name, request.Code, request.Name, request.Code);
        ValidateBranchSettings(request.OpeningHoursJson, request.TaxSettingsJson, request.KitchenRouting);
        var organization = await repository.GetByIdAsync(organizationId, cancellationToken);
        if (organization is null) return null;
        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        if (organization.Branches.Any(e => e.Code.Equals(normalizedCode, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Branch code already exists for this organization.");

        var branch = await repository.AddBranchAsync(new Branch
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, Name = request.Name.Trim(), Code = normalizedCode,
            Address = request.Address?.Trim(), City = request.City?.Trim(), Phone = request.Phone?.Trim(),
            OpeningHoursJson = request.OpeningHoursJson?.Trim(), TaxSettingsJson = request.TaxSettingsJson?.Trim(),
            KitchenRouting = request.KitchenRouting?.Trim()
        }, cancellationToken);
        return Map(branch);
    }

    public async Task<IReadOnlyList<OrganizationMembershipDto>> GetMembershipsAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        (await repository.GetMembershipsAsync(organizationId, cancellationToken)).Select(MapMembership).ToList();

    public async Task<OrganizationMembershipDto?> UpdateMembershipAsync(Guid organizationId, Guid membershipId, UpdateOrganizationMembershipRequest request, CancellationToken cancellationToken = default)
    {
        var role = request.Role.Trim().ToLowerInvariant();
        if (role is not ("owner" or "manager" or "finance" or "member"))
            throw new InvalidOperationException("Organization role must be owner, manager, finance, or member.");
        var memberships = await repository.GetMembershipsAsync(organizationId, cancellationToken);
        var current = memberships.SingleOrDefault(item => item.Id == membershipId);
        if (current is null) return null;
        if (current.IsActive && current.Role == "owner" && (!request.IsActive || role != "owner") &&
            memberships.Count(item => item.IsActive && item.Role == "owner") == 1)
            throw new InvalidOperationException("An organization must keep at least one active owner.");
        var membership = await repository.UpdateMembershipAsync(organizationId, membershipId, role, request.IsActive, cancellationToken);
        return membership is null ? null : MapMembership(membership);
    }

    private static void ValidateNameAndCode(string name, string slug, string branchName, string branchCode)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(branchName))
            throw new InvalidOperationException("Organization and branch names are required.");
        if (string.IsNullOrWhiteSpace(slug) || slug.Any(c => !char.IsLetterOrDigit(c) && c != '-'))
            throw new InvalidOperationException("Slug must contain only letters, numbers, and hyphens.");
        if (string.IsNullOrWhiteSpace(branchCode))
            throw new InvalidOperationException("Branch code is required.");
    }

    private async Task<ApplicationRole> EnsureCompanyAdminRoleAsync(CancellationToken cancellationToken)
    {
        var role = await roleManager.FindByNameAsync("company_admin");
        if (role is null)
        {
            role = new ApplicationRole
            {
                Name = "company_admin",
                Description = "Restaurant organization administrator",
                DefaultRoute = "/admin/food/dashboard",
                IsSystem = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            var createResult = await roleManager.CreateAsync(role);
            if (!createResult.Succeeded)
                throw new InvalidOperationException(string.Join("; ", createResult.Errors.Select(error => error.Description)));
        }

        var permittedCodes = Permissions.All
            .Where(permission => !permission.Code.StartsWith("role.", StringComparison.OrdinalIgnoreCase)
                && !permission.Code.StartsWith("system.", StringComparison.OrdinalIgnoreCase)
                && !permission.Code.Equals("payment.support", StringComparison.OrdinalIgnoreCase))
            .Select(permission => permission.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existing = (await roleManager.GetClaimsAsync(role))
            .Where(claim => claim.Type == "Permission")
            .ToList();
        foreach (var claim in existing.Where(claim => !permittedCodes.Contains(claim.Value)))
            await roleManager.RemoveClaimAsync(role, claim);
        foreach (var code in permittedCodes.Where(code => !existing.Any(claim => claim.Value == code)))
            await roleManager.AddClaimAsync(role, new System.Security.Claims.Claim("Permission", code));

        return role;
    }

    private static void ValidateBranchSettings(string? openingHoursJson, string? taxSettingsJson, string? kitchenRouting)
    {
        ValidateOpeningHours(openingHoursJson);
        if (!string.IsNullOrWhiteSpace(taxSettingsJson))
        {
            using var tax = ParseJsonObject(taxSettingsJson, "Tax settings");
            if (tax.RootElement.TryGetProperty("vatRate", out var rate) &&
                (!rate.TryGetDecimal(out var value) || value is < 0m or > 100m))
                throw new InvalidOperationException("Tax vatRate must be a number from 0 to 100.");
        }
        if (kitchenRouting?.Trim().Length > 100)
            throw new InvalidOperationException("Kitchen routing must be 100 characters or fewer.");
    }

    private static readonly string[] OpeningHoursDays = ["monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday"];
    private static readonly Regex TimePattern = new("^([01]\\d|2[0-3]):[0-5]\\d$", RegexOptions.Compiled);

    // Days may be omitted (treated as closed). Each present day is either the structured
    // { isOpen, openTime, closeTime } object or the legacy "HH:mm-HH:mm" string. A closing
    // time at or before the opening time means the branch closes after midnight, so the only
    // rejected combination is open == close.
    private static void ValidateOpeningHours(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        using var document = ParseJsonObject(json, "Opening hours");
        foreach (var day in OpeningHoursDays)
        {
            if (!document.RootElement.TryGetProperty(day, out var entry)) continue;
            switch (entry.ValueKind)
            {
                case JsonValueKind.String:
                    var parts = entry.GetString()!.Split('-', 2, StringSplitOptions.TrimEntries);
                    if (parts.Length != 2 || !IsValidTimeRange(parts[0], parts[1]))
                        throw new InvalidOperationException($"Opening hours for {day} must be \"HH:mm-HH:mm\" with different opening and closing times.");
                    break;
                case JsonValueKind.Object:
                    ValidateOpeningHoursDay(day, entry);
                    break;
                default:
                    throw new InvalidOperationException($"Opening hours for {day} must be an object or an \"HH:mm-HH:mm\" string.");
            }
        }
    }

    private static void ValidateOpeningHoursDay(string day, JsonElement entry)
    {
        if (!entry.TryGetProperty("isOpen", out var isOpenElement) || (isOpenElement.ValueKind is not JsonValueKind.True and not JsonValueKind.False))
            throw new InvalidOperationException($"Opening hours {day}.isOpen must be a boolean.");
        var hasOpen = entry.TryGetProperty("openTime", out var openElement);
        var hasClose = entry.TryGetProperty("closeTime", out var closeElement);
        if (!isOpenElement.GetBoolean())
        {
            if (hasOpen || hasClose)
                throw new InvalidOperationException($"Closed day {day} must not include opening or closing times.");
            return;
        }
        if (!hasOpen || !hasClose || openElement.ValueKind != JsonValueKind.String || closeElement.ValueKind != JsonValueKind.String
            || !IsValidTimeRange(openElement.GetString()!, closeElement.GetString()!))
            throw new InvalidOperationException($"Open day {day} requires HH:mm opening and closing times that are not equal.");
    }

    private static bool IsValidTimeRange(string open, string close) =>
        TimePattern.IsMatch(open) && TimePattern.IsMatch(close) && !string.Equals(open, close, StringComparison.Ordinal);

    private static JsonDocument ParseJsonObject(string json, string label)
    {
        try
        {
            var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                document.Dispose();
                throw new InvalidOperationException($"{label} must be a JSON object.");
            }
            return document;
        }
        catch (JsonException)
        {
            throw new InvalidOperationException($"{label} contains invalid JSON.");
        }
    }

    private static OrganizationDto Map(Organization organization) => new(
        organization.Id, organization.Name, organization.Slug, organization.LegalName, organization.TaxId,
        organization.CurrencyCode, organization.TimeZone, organization.IsActive,
        organization.Branches.OrderBy(e => e.Name).Select(Map).ToList());

    private static BranchDto Map(Branch branch) => new(branch.Id, branch.Name, branch.Code, branch.Address, branch.City, branch.Phone, branch.IsActive, branch.OpeningHoursJson, branch.TaxSettingsJson, branch.KitchenRouting);
    private static OrganizationMembershipDto MapMembership(OrganizationMembership item) => new(item.Id, item.UserId,
        string.IsNullOrWhiteSpace(item.User.Name) ? item.User.UserName ?? item.UserId.ToString() : item.User.Name,
        item.User.Email, item.Role, item.IsActive, item.User.Employee?.BranchId, item.User.Employee?.Branch?.Name);
}
