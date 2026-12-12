using MakanApp.Infrastructure.Ai;
using Microsoft.Extensions.Options;
using Xunit;

namespace MakanApp.UnitTests.Ai;

public sealed class ScopedAiTransportTests
{
    [Fact]
    public async Task DefaultCannotReadCertificatesOrSend()
    {
        using var transport = new ScopedAiTransport(Options.Create(new ScopedAiTransportOptions()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => transport.PostAsync(new byte[] { 1 }, default));
    }

    [Theory]
    [InlineData("http://10.1.1.1/operation")]
    [InlineData("https://127.0.0.1/operation")]
    [InlineData("https://8.8.8.8/operation")]
    [InlineData("https://example.invalid/")]
    [InlineData("https://example.invalid/operation?next=1")]
    [InlineData("https://example.invalid/operation#fragment")]
    [InlineData("https://user@example.invalid/operation")]
    public void InvalidEndpointFailsBeforeOpeningAConnection(string endpoint)
    {
        Assert.False(ScopedAiTransportOptions.IsValid(new() { Enabled = true, Endpoint = endpoint, ClientCertificateSha256 = new string('a',64) }));
    }

    [Fact]
    public void PrivateEndpointRequiresExplicitCertificateIdentity()
    {
        var config = new ScopedAiTransportOptions { Enabled = true, Endpoint = "https://10.1.1.1/fixture" };
        Assert.False(ScopedAiTransportOptions.IsValid(config));
        config.ClientCertificateSha256 = new string('a', 64);
        Assert.True(ScopedAiTransportOptions.IsValid(config));
    }
}
