using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Modules.IdentityAccess.Infrastructure.Security;
using Xunit;

namespace MediSync.UnitTests;

public sealed class RedisAuthTicketStoreTests
{
    [Fact]
    public async Task Store_Retrieve_And_Remove_Should_RoundTrip_AuthenticationTicket_ServerSide()
    {
        var distributedCache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var ticketStore = new RedisAuthTicketStore(distributedCache);

        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                    new Claim(ClaimTypes.Email, "aswin@medisync.local"),
                ],
                "Identity.Application"));

        var properties = new AuthenticationProperties
        {
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(4),
            IsPersistent = true,
        };

        var ticket = new AuthenticationTicket(principal, properties, "Identity.Application");

        var sessionKey = await ticketStore.StoreAsync(ticket);
        sessionKey.Should().NotBeNullOrWhiteSpace();

        var retrievedTicket = await ticketStore.RetrieveAsync(sessionKey);
        retrievedTicket.Should().NotBeNull();
        retrievedTicket!.Principal.FindFirstValue(ClaimTypes.Email).Should().Be("aswin@medisync.local");

        await ticketStore.RemoveAsync(sessionKey);
        var evictedTicket = await ticketStore.RetrieveAsync(sessionKey);
        evictedTicket.Should().BeNull();
    }
}
