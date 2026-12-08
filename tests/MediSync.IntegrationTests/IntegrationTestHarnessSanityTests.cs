using FluentAssertions;
using WireMock.Server;
using Xunit;

namespace MediSync.IntegrationTests;

public sealed class IntegrationTestHarnessSanityTests
{
    [Fact]
    public void WireMock_Server_Should_Start_And_Allocate_Loopback_Port()
    {
        using var mockServer = WireMockServer.Start();

        mockServer.IsStarted.Should().BeTrue();
        mockServer.Ports.Should().NotBeEmpty();
    }
}
