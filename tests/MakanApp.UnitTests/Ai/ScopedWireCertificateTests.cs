using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MakanApp.Infrastructure.Ai;
using Microsoft.Extensions.Options;
using Xunit;

namespace MakanApp.UnitTests.Ai;

public sealed class ScopedWireCertificateTests
{
    [Fact]
    public void ValidChainAloneDoesNotIdentifyTheBackend()
    {
        using var rootKey = ECDsa.Create();
        var ca = new CertificateRequest("CN=Scoped synthetic CA", rootKey, HashAlgorithmName.SHA256);
        ca.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        var now = DateTimeOffset.UtcNow;
        using var root = ca.CreateSelfSigned(now.AddDays(-2), now.AddDays(1));
        using var client = Issue(root, false, now);
        using var other = Issue(root, false, now);
        using var server = Issue(root, true, now);
        using var expired = Issue(root, false, now.AddDays(-1));
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(root);
        // این CA فقط در حافظهٔ تست است و CRL ندارد. سیاست آنلاین انتقال واقعی تغییر نمی‌کند.
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        Assert.True(chain.Build(client));
        Assert.True(chain.Build(other));
        Assert.False(chain.Build(expired));
        var pin = client.GetCertHashString(HashAlgorithmName.SHA256);
        Assert.True(ScopedAiTransport.MatchesClientIdentity(client, pin));
        Assert.False(ScopedAiTransport.MatchesClientIdentity(other, pin));
        Assert.False(ScopedAiTransport.MatchesClientIdentity(server, server.GetCertHashString(HashAlgorithmName.SHA256)));
        Assert.True(ScopedAiTransport.MatchesServerIdentity(server, SslPolicyErrors.None));
        Assert.False(ScopedAiTransport.MatchesServerIdentity(client, SslPolicyErrors.None));
        Assert.False(ScopedAiTransport.MatchesServerIdentity(server, SslPolicyErrors.RemoteCertificateNameMismatch));
        Assert.False(ScopedAiTransport.MatchesServerIdentity(server, SslPolicyErrors.RemoteCertificateChainErrors));
        Assert.False(ScopedAiTransport.MatchesServerIdentity(null, SslPolicyErrors.RemoteCertificateNotAvailable));
    }

    [Fact]
    public void OnlyTheVersionedRouteEnablesTheWireClient()
    {
        using var target = Transport(ScopedWireContract.Route);
        using var wrong = Transport("/other");
        Assert.True(target.Ready);
        Assert.False(wrong.Ready);
    }

    private static ScopedAiTransport Transport(string path) => new(Options.Create(new ScopedAiTransportOptions
        { Enabled = true, Endpoint = "https://scoped.invalid" + path, ClientCertificateSha256 = new string('a', 64) }));

    private static X509Certificate2 Issue(X509Certificate2 issuer, bool server, DateTimeOffset at)
    {
        using var key = ECDsa.Create();
        var request = new CertificateRequest("CN=synthetic.invalid", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new(server ? "1.3.6.1.5.5.7.3.1" : "1.3.6.1.5.5.7.3.2") }, true));
        return request.Create(issuer, at.AddMinutes(-2), at.AddMinutes(2), RandomNumberGenerator.GetBytes(16));
    }
}
