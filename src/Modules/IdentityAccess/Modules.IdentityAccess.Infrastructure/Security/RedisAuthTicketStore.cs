using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Distributed;

namespace Modules.IdentityAccess.Infrastructure.Security;

public sealed class RedisAuthTicketStore(
    IDistributedCache distributedCache) : ITicketStore
{
    private const string KeyPrefix = "auth:session:";
    private static readonly TimeSpan DefaultSessionLifetime = TimeSpan.FromHours(8);

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var randomBytes = RandomNumberGenerator.GetBytes(32);
        var ticketKey = Convert.ToHexString(randomBytes).ToLowerInvariant();
        await RenewAsync(ticketKey, ticket);
        return ticketKey;
    }

    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        var serializedTicket = TicketSerializer.Default.Serialize(ticket);
        var entryOptions = new DistributedCacheEntryOptions();

        if (ticket.Properties.ExpiresUtc is { } expiresUtc)
        {
            var remainingLifetime = expiresUtc - DateTimeOffset.UtcNow;
            entryOptions.AbsoluteExpirationRelativeToNow =
                remainingLifetime > TimeSpan.Zero ? remainingLifetime : DefaultSessionLifetime;
        }
        else
        {
            entryOptions.AbsoluteExpirationRelativeToNow = DefaultSessionLifetime;
        }

        await distributedCache.SetAsync(BuildCacheKey(key), serializedTicket, entryOptions);
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        var serializedTicket = await distributedCache.GetAsync(BuildCacheKey(key));
        if (serializedTicket is null || serializedTicket.Length == 0)
        {
            return null;
        }

        return TicketSerializer.Default.Deserialize(serializedTicket);
    }

    public async Task RemoveAsync(string key)
    {
        await distributedCache.RemoveAsync(BuildCacheKey(key));
    }

    private static string BuildCacheKey(string key) => $"{KeyPrefix}{key}";
}
