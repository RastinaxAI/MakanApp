using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Options;

namespace MakanApp.Infrastructure.Ai;

public sealed class ScopedAiTransportOptions
{
    public bool Enabled { get; set; }
    public string? Endpoint { get; set; }
    public string? ClientCertificateSha256 { get; set; }

    public static bool IsValid(ScopedAiTransportOptions value) => !value.Enabled ||
        Uri.TryCreate(value.Endpoint, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        !uri.IsLoopback && uri.HostNameType is UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6 &&
        uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0 && uri.AbsolutePath.Length > 1 &&
        value.ClientCertificateSha256 is { Length: 64 } digest && digest.All(char.IsAsciiHexDigit) &&
        (!IPAddress.TryParse(uri.IdnHost, out var ip) || IsPrivateAddress(ip));

    internal static bool IsPrivateAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        var bytes = address.GetAddressBytes();
        return bytes.Length == 4 ? bytes[0] == 10 || bytes[0] == 172 && bytes[1] is >= 16 and <= 31 ||
            bytes[0] == 192 && bytes[1] == 168 : (bytes[0] & 0xfe) == 0xfc;
    }
}

// فقط آداپتر مورد اعتماد آینده فراخواننده است. مسیر، هدر و هویت همتا از درخواست کاربر گرفته نمی‌شوند.
public sealed class ScopedAiTransport : IDisposable, IScopedWireEndpoint
{
    private readonly Uri? _endpoint;
    private readonly Lazy<(HttpClient Client, X509Certificate2 Certificate)>? _connection;

    public ScopedAiTransport(IOptions<ScopedAiTransportOptions> options)
    {
        var config = options.Value;
        if (!ScopedAiTransportOptions.IsValid(config)) throw new InvalidOperationException("تنظیمات انتقال Scoped معتبر نیست.");
        if (!config.Enabled) return;
        _endpoint = new Uri(config.Endpoint!);
        var digest = config.ClientCertificateSha256!;
        _connection = new(() => Connect(_endpoint, digest));
    }

    public bool Ready => _endpoint?.AbsolutePath == ScopedWireContract.Route;

    public static bool MatchesClientIdentity(X509Certificate2 certificate, string digest) =>
        string.Equals(certificate.GetCertHashString(HashAlgorithmName.SHA256), digest, StringComparison.OrdinalIgnoreCase) &&
        HasUsage(certificate, "1.3.6.1.5.5.7.3.2");

    private static bool HasUsage(X509Certificate2 certificate, string oid) =>
        certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().Any(e => e.EnhancedKeyUsages.Cast<Oid>().Any(o => o.Value == oid));

    public static bool MatchesServerIdentity(X509Certificate? certificate, SslPolicyErrors errors) =>
        errors == SslPolicyErrors.None && certificate is X509Certificate2 server && HasUsage(server, "1.3.6.1.5.5.7.3.1");

    public async Task<HttpResponseMessage> PostAsync(ReadOnlyMemory<byte> json, CancellationToken ct)
    {
        if (_connection is null) throw new InvalidOperationException("انتقال Scoped غیرفعال است.");
        if (json.Length is 0 or > 1048576) throw new ArgumentOutOfRangeException(nameof(json));
        using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint);
        request.Content = new ReadOnlyMemoryContent(json);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        var response = await _connection.Value.Client.SendAsync(request, ct);
        if ((int)response.StatusCode is >= 300 and < 400)
        {
            response.Dispose();
            throw new HttpRequestException("تغییر مقصد Scoped مجاز نیست.");
        }
        return response;
    }

    private static (HttpClient, X509Certificate2) Connect(Uri endpoint, string digest)
    {
        using var store = new X509Store(StoreName.My, StoreLocation.LocalMachine);
        store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
        var cert = store.Certificates.SingleOrDefault(c =>
            c.HasPrivateKey && MatchesClientIdentity(c, digest))
            ?? throw new InvalidOperationException("گواهی معتبر هویت کلاینت Scoped در دسترس نیست.");
        using var chain = new X509Chain();
        chain.ChainPolicy.ApplicationPolicy.Add(new Oid("1.3.6.1.5.5.7.3.2"));
        chain.ChainPolicy.RevocationMode = X509RevocationMode.Online;
        if (!chain.Build(cert))
        {
            cert.Dispose();
            throw new InvalidOperationException("زنجیرهٔ گواهی کلاینت Scoped معتبر نیست.");
        }
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseCookies = false, UseProxy = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, certificate, _, errors) => MatchesServerIdentity(certificate, errors),
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                CertificateRevocationCheckMode = X509RevocationMode.Online, ClientCertificates = [cert]
            },
            ConnectCallback = async (context, ct) =>
            {
                var target = context.DnsEndPoint;
                if (!target.Host.Equals(endpoint.IdnHost, StringComparison.OrdinalIgnoreCase) || target.Port != endpoint.Port)
                    throw new HttpRequestException("مقصد Scoped مجاز نیست.");
                var addresses = await Dns.GetHostAddressesAsync(target.Host, ct);
                if (addresses.Length == 0 || !addresses.All(ScopedAiTransportOptions.IsPrivateAddress))
                    throw new HttpRequestException("نشانی مقصد Scoped در شبکهٔ خصوصی مجاز نیست.");
                // اتصال به همان IPهای بررسی‌شده؛ اعتبار نام TLS همچنان توسط پلتفرم بررسی می‌شود.
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
                try { await socket.ConnectAsync(addresses, target.Port, ct); return new NetworkStream(socket, ownsSocket: true); }
                catch { socket.Dispose(); throw; }
            }
        };
        return (new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(35), MaxResponseContentBufferSize = 1048576 }, cert);
    }

    public void Dispose()
    {
        if (_connection?.IsValueCreated != true) return;
        _connection.Value.Client.Dispose();
        _connection.Value.Certificate.Dispose();
    }
}
