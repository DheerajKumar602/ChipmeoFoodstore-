using FoodstoreApi.Usecase.Interfaces;
using FoodstoreApi.Usecase.DTOs.Addon;
using FoodstoreApi.Usecase.Utils;
using FoodstoreApi.Core.Constants;
using FoodstoreApi.Core.Entities;
using Microsoft.Extensions.Caching.Distributed;

namespace FoodstoreApi.Usecase.Services;

public class AddonService : IAddonService
{
    private readonly IAddonRepository _repository;
    private readonly IDistributedCache _cache;
    private readonly ITenantContext _tenantContext;

    public AddonService(IAddonRepository repository, IDistributedCache cache, ITenantContext tenantContext)
    {
        _repository = repository;
        _cache = cache;
        _tenantContext = tenantContext;
    }

    public async Task<IEnumerable<AddonDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _cache.GetOrSetAsync(AllKey(_tenantContext.CacheScope), async () =>
        {
            var addons = await _repository.GetAllAsync(cancellationToken);
            return addons.Select(MapToDto).ToList();
        }, TimeSpan.FromMinutes(30), cancellationToken);
    }

    public async Task<AddonDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var addon = await _repository.GetByIdAsync(id, cancellationToken);
        return addon == null ? null : MapToDto(addon);
    }

    public async Task<AddonDto> CreateAsync(CreateAddonDto dto, CancellationToken cancellationToken = default)
    {
        Validate(dto);
        var branchId = RequireBranchId();
        var addon = new Addon
        {
            Name = dto.Name,
            Price = dto.Price,
            IsActive = dto.IsActive,
            BranchId = branchId,

        };

        var created = await _repository.CreateAsync(addon, cancellationToken);
        await InvalidateListCachesAsync(branchId, cancellationToken);
        return MapToDto(created);
    }

    public async Task<bool> UpdateAsync(Guid id, CreateAddonDto dto, CancellationToken cancellationToken = default)
    {
        Validate(dto);
        var addon = await _repository.GetByIdAsync(id, cancellationToken);
        if (addon == null) return false;
        var branchId = RequireBranchId();
        if (addon.BranchId != branchId)
            throw new InvalidOperationException("The add-on does not belong to the active branch.");

        addon.Name = dto.Name;
        addon.Price = dto.Price;
        addon.IsActive = dto.IsActive;

        var result = await _repository.UpdateAsync(addon, cancellationToken);
        if (result)
        {
            await InvalidateListCachesAsync(branchId, cancellationToken);
            await _cache.RemoveAsync(CacheKeys.Addons.ById(id), cancellationToken);
        }
        return result;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var addon = await _repository.GetByIdAsync(id, cancellationToken);
        if (addon == null) return false;
        var branchId = RequireBranchId();
        if (addon.BranchId != branchId)
            throw new InvalidOperationException("The add-on does not belong to the active branch.");

        var result = await _repository.DeleteAsync(id, cancellationToken);
        if (result)
        {
            await InvalidateListCachesAsync(branchId, cancellationToken);
            await _cache.RemoveAsync(CacheKeys.Addons.ById(id), cancellationToken);
        }
        return result;
    }

    private static AddonDto MapToDto(Addon addon)
    {
        return new AddonDto
        {
            Id = addon.Id,
            Name = addon.Name,
            Price = addon.Price,
            IsActive = addon.IsActive ?? true,
            CreatedAt = addon.CreatedAt,
            UpdatedAt = addon.UpdatedAt,
            CreatedBy = addon.CreatedBy,
            UpdatedBy = addon.UpdatedBy
        };
    }

    private static string AllKey(string scope) => $"{CacheKeys.Addons.All}:{scope}";
    private static string MenuItemsKey(string scope) => $"{CacheKeys.MenuItems.All}:{scope}";
    private Guid RequireBranchId() => _tenantContext.BranchId ?? throw new InvalidOperationException("An active branch is required.");

    private async Task InvalidateListCachesAsync(Guid branchId, CancellationToken cancellationToken)
    {
        await _cache.RemoveForBranchScopesAsync(AllKey, branchId, cancellationToken);
        await _cache.RemoveForBranchScopesAsync(MenuItemsKey, branchId, cancellationToken);
    }

    private static void Validate(CreateAddonDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Add-on name is required.");
        if (dto.Price < 0)
            throw new InvalidOperationException("Add-on price cannot be negative.");
    }
}
