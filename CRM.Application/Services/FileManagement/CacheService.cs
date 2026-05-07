using CRM.Application.Services.FileManagement.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace CRM.Application.Services.FileManagement;

/// <summary>
/// Memory-based caching service with pattern-based invalidation support
/// </summary>
public class CacheService : ICacheService
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<CacheService> _logger;
    private readonly ConcurrentDictionary<string, byte> _allKeys = new();

    // Default TTL values for different cache types
    private static readonly TimeSpan FolderMetadataTTL = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan FileListingTTL = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan TokenTTL = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan NotificationTTL = TimeSpan.FromMinutes(1);

    public CacheService(IMemoryCache cache, ILogger<CacheService> logger)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Retrieves a cached value by key
    /// </summary>
    public Task<T?> GetAsync<T>(string key)
    {
        try
        {
            if (_cache.TryGetValue(key, out T? value))
            {
                _logger.LogDebug("Cache hit for key: {Key}", key);
                return Task.FromResult(value);
            }

            _logger.LogDebug("Cache miss for key: {Key}", key);
            return Task.FromResult<T?>(default);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving cache key: {Key}", key);
            return Task.FromResult<T?>(default);
        }
    }

    /// <summary>
    /// Stores a value in cache with optional expiry
    /// </summary>
    public Task SetAsync<T>(string key, T value, TimeSpan? expiry = null)
    {
        try
        {
            var ttl = expiry ?? GetDefaultTTL(key);
            
            var options = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(ttl)
                .RegisterPostEvictionCallback((k, v, reason, state) =>
                {
                    _allKeys.TryRemove(k.ToString()!, out _);
                });

            _cache.Set(key, value, options);
            _allKeys.TryAdd(key, 0);
            
            _logger.LogDebug("Cached key: {Key} with TTL: {TTL}", key, ttl);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error setting cache key: {Key}", key);
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Removes a specific cache entry by key
    /// </summary>
    public Task RemoveAsync(string key)
    {
        try
        {
            _cache.Remove(key);
            _allKeys.TryRemove(key, out _);
            _logger.LogDebug("Removed cache key: {Key}", key);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing cache key: {Key}", key);
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Removes all cache entries matching a pattern (e.g., "folder:*")
    /// </summary>
    public Task RemoveByPatternAsync(string pattern)
    {
        try
        {
            // Convert Redis-style glob pattern to regex
            var regexPattern = "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$";
            var regex = new Regex(regexPattern, RegexOptions.IgnoreCase);

            var keysToRemove = _allKeys.Keys.Where(k => regex.IsMatch(k)).ToList();

            foreach (var key in keysToRemove)
            {
                _cache.Remove(key);
                _allKeys.TryRemove(key, out _);
            }

            if (keysToRemove.Count > 0)
            {
                _logger.LogDebug("Removed {Count} cache keys matching pattern: {Pattern}", keysToRemove.Count, pattern);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing cache keys by pattern: {Pattern}", pattern);
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Publishes a cache invalidation message (NO-OP in memory-only mode)
    /// </summary>
    public Task PublishInvalidationAsync(string channel, string key)
    {
        _logger.LogDebug("Local invalidation published (NO-OP): {Channel} for key: {Key}", channel, key);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Subscribes to a cache invalidation channel (NO-OP in memory-only mode)
    /// </summary>
    public Task SubscribeToInvalidationAsync(string channel, Action<string> handler)
    {
        _logger.LogInformation("Local invalidation subscription (NO-OP): {Channel}", channel);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Determines the default TTL based on the cache key prefix
    /// </summary>
    private TimeSpan GetDefaultTTL(string key)
    {
        if (key.StartsWith("folder:"))
            return FolderMetadataTTL;
        
        if (key.StartsWith("file:"))
            return FileListingTTL;
        
        if (key.StartsWith("token:"))
            return TokenTTL;
        
        if (key.StartsWith("user:") && key.Contains("notif"))
            return NotificationTTL;
        
        // Default TTL for unrecognized keys
        return TimeSpan.FromMinutes(5);
    }
}
