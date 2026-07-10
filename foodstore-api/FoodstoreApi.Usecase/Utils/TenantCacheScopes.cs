namespace FoodstoreApi.Usecase.Utils;

/// <summary>
/// Canonical cache-scope names shared by <c>ITenantContext.CacheScope</c> producers and
/// the services that key list caches by scope.
/// </summary>
public static class TenantCacheScopes
{
    public const string System = "system";
    public const string Platform = "platform";
    public const string Unscoped = "unscoped";

    public static string Branch(Guid branchId) => $"branch:{branchId:N}";

    /// <summary>
    /// Every scope whose cached lists may include data from the given branch: the branch
    /// itself plus the unscoped platform and system views. Mutations must invalidate all
    /// of them, not just the caller's own scope.
    /// </summary>
    public static IReadOnlyList<string> AffectedBy(Guid? branchId) =>
        branchId.HasValue
            ? [Branch(branchId.Value), Platform, System]
            : [Platform, System];
}
