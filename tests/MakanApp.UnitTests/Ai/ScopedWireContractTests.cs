using System.Collections.Immutable;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MakanApp.Application.Ai;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Ai;
using Xunit;

namespace MakanApp.UnitTests.Ai;

public sealed class ScopedWireContractTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public async Task ChatAndStreamPinEachExchangeToFreshAuthority(bool stream, int count)
    {
        var peer = new Peer();
        var frames = await peer.Run(stream);
        Assert.Equal(count - 1, frames.Count);
        Assert.Equal("done", frames[^1].State);
        Assert.Equal(count, peer.Requests.Count);
        Assert.Equal(1 + 2 * frames.Count, peer.Reads);
        Assert.Single(peer.Requests.Select(r => r.Binding.CorrelationId).Distinct());
        Assert.Equal(count, peer.Requests.Select(r => r.Binding.RequestId).Distinct().Count());
        Assert.Equal(Enumerable.Range(0, count), peer.Requests.Select(r => r.Binding.Sequence));
        Assert.Null(peer.Requests[0].Question);
        Assert.Equal("synthetic", peer.Requests[1].Question);
        if (stream) Assert.Null(peer.Requests[2].Question);

        var request = peer.Requests[0];
        var bytes = ScopedWireContract.Encode(request);
        Assert.DoesNotContain(peer.Session.ToString(), Encoding.UTF8.GetString(bytes));
        var root = JsonNode.Parse(bytes)!;
        var principal = root["authority"]!["principal"]!;
        Assert.Contains("school_id", principal.AsObject().Select(x => x.Key));
        Assert.Null(principal["school_id"]);
        Assert.Equal("Teacher", principal["effective_role"]!.GetValue<string>());
        Assert.Equal(peer.Member, principal["teacher_id"]!.GetValue<Guid>());
        Assert.Null(root["authority"]!["publications"]![0]!["versions"]![0]!["uploaded_by_role"]);
        Assert.EndsWith("Z", root["authority"]!["expires_at_utc"]!.GetValue<string>());
        Assert.Equal("teacher_assignment", Assert.Single(request.Authority.Relations));
        Assert.Equal(Assert.Single(request.Authority.Publications).SourceId, Assert.Single(request.Authority.AllowedPublications).SourceId);
    }

    [Theory]
    [InlineData("revision")]
    [InlineData("nonce")]
    [InlineData("replay")]
    [InlineData("source")]
    [InlineData("digest")]
    [InlineData("version")]
    [InlineData("file")]
    [InlineData("duplicate")]
    [InlineData("incomplete")]
    [InlineData("null")]
    [InlineData("extra")]
    [InlineData("casing")]
    [InlineData("omitted")]
    [InlineData("duplicate-field")]
    [InlineData("partial")]
    [InlineData("oversize")]
    public async Task InvalidEnvelopeStopsBeforeConsumption(string mutation)
    {
        var peer = new Peer { Fault = mutation };
        var error = await Assert.ThrowsAsync<AiServiceException>(() => peer.Run());
        Assert.Equal(AiServiceErrorCodes.ResponseInvalid, error.Code);
        Assert.Single(peer.Requests);
        Assert.Empty(peer.Delivered);
    }

    [Theory]
    [InlineData("index_version_mismatch", 409, AiSourceErrorCodes.NotReady)]
    [InlineData("revoked_authority", 403, AiSourceErrorCodes.NotAllowed)]
    [InlineData("snapshot_mismatch", 409, AiSourceErrorCodes.ContextMismatch)]
    [InlineData("replay", 409, AiSourceErrorCodes.OperationConflict)]
    [InlineData("source_missing", 404, AiSourceErrorCodes.NotFound)]
    [InlineData("service_unavailable", 503, AiServiceErrorCodes.ServiceUnavailable)]
    [InlineData("timeout", 504, AiServiceErrorCodes.ServiceTimeout)]
    [InlineData("timeout", 403, AiServiceErrorCodes.ResponseInvalid)]
    [InlineData("unknown", 404, AiServiceErrorCodes.ResponseInvalid)]
    public async Task PeerErrorRequiresMatchingCodeAndStatus(string code, int status, string mapped)
    {
        var peer = new Peer { Status = status, Fault = code };
        var error = await Assert.ThrowsAsync<AiServiceException>(() => peer.Run());
        Assert.Equal(mapped, error.Code);
        Assert.Single(peer.Requests);
    }

    [Theory]
    [InlineData(2, 1, 0)]
    [InlineData(3, 2, 0)]
    [InlineData(4, 2, 1)]
    [InlineData(5, 3, 1)]
    public async Task RevokeAtEachBoundaryStopsConsumptionOrDelivery(int read, int calls, int delivered)
    {
        var peer = new Peer { RevokeAt = read };
        var error = await Assert.ThrowsAsync<AiServiceException>(() => peer.Run(true));
        Assert.Equal(AiSourceErrorCodes.ContextMismatch, error.Code);
        Assert.Equal(calls, peer.Requests.Count);
        Assert.Equal(delivered, peer.Delivered.Count);
        Assert.DoesNotContain(peer.Delivered, f => f.State == "done");
    }

    [Theory]
    [InlineData("swap-after-prepare", AiServiceErrorCodes.ResponseInvalid)]
    [InlineData("invalid-chat-delta", AiServiceErrorCodes.ResponseInvalid)]
    [InlineData("timeout-on-consume", AiServiceErrorCodes.ServiceTimeout)]
    [InlineData("broken-transport", AiServiceErrorCodes.ServiceUnavailable)]
    public async Task NoFallbackOrRetryAfterConsumption(string fault, string code)
    {
        var peer = new Peer { Fault = fault };
        var error = await Assert.ThrowsAsync<AiServiceException>(() => peer.Run());
        Assert.Equal(code, error.Code);
        Assert.Equal(2, peer.Requests.Count);
        Assert.Empty(peer.Delivered);
    }

    [Theory]
    [InlineData("chat-prepare")]
    [InlineData("chat-consume")]
    [InlineData("stream-prepare")]
    [InlineData("stream-consume")]
    [InlineData("stream-next")]
    public void HandoffSamplesRoundTripWithoutChangingFields(string name)
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "MakanApp.sln"))) root = root.Parent;
        Assert.NotNull(root);
        var folder = Path.Combine(root.FullName, "docs", "ai-handoff", "scoped-learning-sources-step8b", "Fixtures", "examples");
        var raw = File.ReadAllBytes(Path.Combine(folder, name + "-request.json"));
        var request = ScopedWireContract.Decode<ScopedWireRequest>(raw);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(raw), JsonNode.Parse(ScopedWireContract.Encode(request))));
        var reply = File.ReadAllBytes(Path.Combine(folder, name + "-response.json"));
        var response = ScopedWireContract.Decode<ScopedWireResponse>(reply);
        Assert.Equal(request.Binding, response.Binding);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(reply), JsonSerializer.SerializeToNode(response, Json)));
        ScopedWireContract.ValidateEvidence(request.Authority, response.Evidence);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AdapterBindsSessionAndVersionIdsAcrossOneExchange(bool stream)
    {
        var peer = new Peer();
        await peer.Run(stream);
        var first = peer.Requests[0];
        var adapter = Assert.IsType<WireAdapterBinding>(first.Authority.Adapter);
        Assert.Equal("scoped-v1.1", first.Binding.Version);
        Assert.Equal(64, adapter.SessionBindingId.Length);
        Assert.True(adapter.EffectiveSessionExpiresAtUtc >= first.Authority.ExpiresAtUtc);
        Assert.All(peer.Requests, r => Assert.Equal(adapter.SessionBindingId, r.Authority.Adapter!.SessionBindingId));
        var source = Assert.Single(first.Authority.Publications);
        var binding = Assert.Single(adapter.Bindings);
        Assert.Equal(source.SourceId, binding.SourceAssetId);
        Assert.Equal($"{source.SourceId:D}:1", binding.PublicationId);
        Assert.Equal(binding.PublicationId, Assert.Single(binding.SourceVersionIds));
        Assert.Null(binding.PrivateOwnerUserId);
        Assert.Null(binding.PrivateOrganizationId);
        Assert.Null(binding.PrivateMembershipId);
        Assert.Null(binding.PrivateLearnerId);
        Assert.DoesNotContain(peer.Session.ToString(), Encoding.UTF8.GetString(ScopedWireContract.Encode(first)));
        Assert.Throws<AiServiceException>(() => ScopedWireContract.Encode(first with
            { Authority = first.Authority with { Adapter = null } }));
    }

    [Fact]
    public async Task LaterSessionCannotReplayAnEarlierBinding()
    {
        var peer = new Peer();
        var service = new ScopedLearningSourceService(peer, TimeProvider.System);
        var user = Guid.NewGuid();
        KnowledgeSourceVersion[] selection = [new(peer.Source, 1)];
        var a = await service.PrepareAsync(user, peer.Session, ScopedLearningSourceKind.ClassShared, selection, default);
        var b = await service.PrepareAsync(user, Guid.NewGuid(), ScopedLearningSourceKind.ClassShared, selection, default);
        Assert.NotEqual(ScopedWireContract.Map(a).Adapter!.SessionBindingId, ScopedWireContract.Map(b).Adapter!.SessionBindingId);
        await Assert.ThrowsAsync<AiServiceException>(() => service.RevalidateAsync(user, b.Read.Principal.SessionId, a, default));
    }

    [Theory]
    [InlineData("future-publication")]
    [InlineData("future-file")]
    public async Task FutureProvenanceStopsBeforeAnyNetworkCall(string fault)
    {
        var peer = new Peer { Fault = fault };
        var error = await Assert.ThrowsAsync<AiServiceException>(() => peer.Run());
        Assert.Equal(AiSourceErrorCodes.NotReady, error.Code);
        Assert.Empty(peer.Requests);
    }

    [Fact]
    public async Task DisabledTransportNeverReadsOrSends()
    {
        var peer = new Peer { Ready = false };
        var error = await Assert.ThrowsAsync<AiServiceException>(() => peer.Run());
        Assert.Equal(AiServiceErrorCodes.FeatureDisabled, error.Code);
        Assert.Empty(peer.Requests);
        Assert.Equal(0, peer.Reads);
    }

    private sealed class Peer : IScopedLearningSourceStore, IScopedWireEndpoint
    {
        private readonly Guid _actor = Guid.NewGuid(), _source = Guid.NewGuid(), _file = Guid.NewGuid(),
            _org = Guid.NewGuid(), _class = Guid.NewGuid(), _creator = Guid.NewGuid();
        public Guid Source => _source;
        public Guid Session { get; } = Guid.NewGuid();
        public Guid Member { get; } = Guid.NewGuid();
        public List<ScopedWireRequest> Requests { get; } = [];
        public List<ScopedWireResponse> Delivered { get; } = [];
        public int Reads { get; private set; }
        public string? Fault { get; init; }
        public bool Ready { get; init; } = true;
        public int Status { get; init; } = 200;
        public int RevokeAt { get; init; }

        public async Task<List<ScopedWireResponse>> Run(bool stream = false)
        {
            var client = new ScopedWireClient(new(this, TimeProvider.System), this);
            await foreach (var frame in client.ExchangeAsync(_actor, Session, ScopedLearningSourceKind.ClassShared,
                [new(_source, 1)], "synthetic", stream, default))
                Delivered.Add(frame);
            return Delivered;
        }

        public Task<ScopedSourceRead> ReadAsync(Guid user, Guid session, ScopedLearningSourceKind kind,
            ImmutableArray<KnowledgeSourceVersion> selection, CancellationToken ct)
        {
            var auth = new string(++Reads == RevokeAt ? 'c' : 'a', 64);
            return Task.FromResult(new ScopedSourceRead(new(user, session, _org, Member, OrganizationRole.Teacher, _class, null, null),
                auth, new string('b', 64), DateTimeOffset.UtcNow.AddMinutes(6),
                [new(_source, 1, "synthetic", Fault == "future-publication" ? DateTime.UtcNow.AddDays(1) : DateTime.UnixEpoch,
                    [new(1, _file, _creator, null, new string('d', 64), 100, "application/pdf",
                        Fault == "future-file" ? DateTime.UtcNow.AddDays(1) : DateTime.UnixEpoch)], _creator)]));
        }

        public Task<HttpResponseMessage> PostAsync(ReadOnlyMemory<byte> json, CancellationToken ct)
        {
            var request = JsonSerializer.Deserialize<ScopedWireRequest>(json.Span, Json)!;
            Requests.Add(request);
            var b = request.Binding;
            var evidence = new WireEvidence(_source, 1, _file, new string('d', 64), "idx", new string('a', 64), "chunk", new string('e', 64), 1, false);
            if (Status != 200)
                return Reply(JsonSerializer.Serialize(new ScopedWireError(b.Version, b.CorrelationId, b.RequestId, Fault!), Json));
            if (b.Sequence == 0)
            {
                b = Fault switch
                {
                    "revision" => b with { AuthorizationRevision = new string('e', 64) },
                    "nonce" => b with { RequestId = Guid.NewGuid() },
                    "replay" => b with { Sequence = 3 },
                    _ => b
                };
                WireEvidence[] items = Fault switch
                {
                    "source" => [evidence with { SourceId = Guid.NewGuid() }],
                    "digest" => [evidence with { Sha256 = new string('a', 64) }],
                    "version" => [evidence with { PublishedVersion = 2 }],
                    "file" => [evidence with { FileId = Guid.NewGuid() }],
                    "duplicate" => [evidence, evidence],
                    "incomplete" => [],
                    "null" => [null!],
                    _ => [evidence]
                };
                var body = JsonSerializer.Serialize(new ScopedWireResponse(b, "ready", null, items), Json);
                return Reply(Fault switch
                {
                    "extra" => "{\"session\":1," + body[1..],
                    "duplicate-field" => "{\"text\":null," + body[1..],
                    "omitted" => body.Replace("\"text\":null,", ""),
                    "casing" => body.Replace("request_id", "requestId"),
                    "partial" => body.Replace("ready", "partial"),
                    "oversize" => new string(' ', ScopedWireContract.MaxBytes) + body,
                    _ => body
                });
            }
            if (Fault == "timeout-on-consume") throw new TaskCanceledException();
            if (Fault == "broken-transport") throw new HttpRequestException();
            if (Fault == "swap-after-prepare") evidence = evidence with { IndexRevision = "other" };
            var delta = b.Mode == "stream" && b.Sequence == 1 || Fault == "invalid-chat-delta";
            return Reply(JsonSerializer.Serialize(new ScopedWireResponse(b, delta ? "delta" : "done", "synthetic", [evidence]), Json));
        }

        private Task<HttpResponseMessage> Reply(string body) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)Status)
            { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }
}
