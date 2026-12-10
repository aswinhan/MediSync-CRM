namespace MediSync.IntegrationTests;

[TestClass]
public sealed class IntegrationTestHarnessSanityTests
{
    [TestMethod]
    public void WireMock_Server_Should_Start_And_Allocate_Loopback_Port()
    {
        using var mockServer = WireMockServer.Start();

        mockServer.IsStarted.Should().BeTrue();
        mockServer.Ports.Should().NotBeEmpty();
    }
}
