namespace CRM.Application.Services.FileManagement.Interfaces;

/// <summary>
/// Service for managing application-level caching with invalidation support
/// </summary>
public interface ICacheService
{
    /// <summary>
    /// Retrieves a cached value by key
    /// </summary>
    Task<T?> GetAsync<T>(string key);

    /// <summary>
    /// Stores a value in cache with optional expiry
    /// </summary>
    Task SetAsync<T>(string key, T value, TimeSpan? expiry = null);

    /// <summary>
    /// Removes a specific cache entry by key
    /// </summary>
    Task RemoveAsync(string key);

    /// <summary>
    /// Removes all cache entries matching a pattern (e.g., "folder:*")
    /// </summary>
    Task RemoveByPatternAsync(string pattern);

    /// <summary>
    /// Publishes a cache invalidation message
    /// </summary>
    Task PublishInvalidationAsync(string channel, string key);

    /// <summary>
    /// Subscribes to a cache invalidation channel
    /// </summary>
    Task SubscribeToInvalidationAsync(string channel, Action<string> handler);
}
