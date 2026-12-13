using System.Collections.Immutable;
using MakanApp.Application.Ai;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Organization;
using Xunit;

namespace MakanApp.UnitTests.Ai;

public sealed class ScopedLearningSourceServiceTests
{
    private readonly Clock _clock = new();
    private readonly Store _store = new();
    private readonly Guid _user = Guid.NewGuid(), _session = Guid.NewGuid();
    private readonly KnowledgeSourceVersion _source = new(Guid.NewGuid(), 1);
    private Task<ScopedSourceSnapshot> Prepare() => new ScopedLearningSourceService(_store, _clock)
        .PrepareAsync(_user, _session, ScopedLearningSourceKind.ClassShared, [_source], default);

    [Fact]
    public async Task ExpiryIsExclusiveAndShortenedByTheRealSessionExpiry()
    {
        _store.SessionExpiry = _clock.Now.AddSeconds(19);
        var snapshot = await Prepare();
        Assert.Equal(_store.SessionExpiry, snapshot.ExpiresAtUtc);
        var service = new ScopedLearningSourceService(_store, _clock);
        _clock.Now = snapshot.ExpiresAtUtc.AddTicks(-1);
        await service.RevalidateAsync(_user, _session, snapshot, default);
        _clock.Now = snapshot.ExpiresAtUtc;
        await Assert.ThrowsAsync<AiServiceException>(() => service.RevalidateAsync(_user, _session, snapshot, default));
        Assert.Equal(2, _store.Reads);
    }

    [Theory]
    [InlineData("content")]
    [InlineData("authorization")]
    [InlineData("class")]
    [InlineData("session")]
    [InlineData("user")]
    [InlineData("clock")]
    [InlineData("shortened-session")]
    public async Task RevalidationRejectsChangedBinding(string change)
    {
        var snapshot = await Prepare();
        Assert.Equal(TimeSpan.FromMinutes(5), snapshot.ExpiresAtUtc - snapshot.IssuedAtUtc);
        if (change == "content") _store.Content = "changed";
        if (change == "authorization") _store.Authorization = "changed";
        if (change == "class") _store.Class = Guid.NewGuid();
        if (change == "shortened-session") _store.SessionExpiry = snapshot.ExpiresAtUtc.AddSeconds(-1);
        if (change == "clock") _clock.Now = snapshot.IssuedAtUtc.AddTicks(-1);
        var service = new ScopedLearningSourceService(_store, _clock);
        await Assert.ThrowsAsync<AiServiceException>(() => service.RevalidateAsync(change == "user" ? Guid.NewGuid() : _user,
            change == "session" ? Guid.NewGuid() : _session, snapshot, default));
    }

    [Fact]
    public async Task EmptyDuplicateOrOversizedSelectionIsRejectedBeforeRead()
    {
        var service = new ScopedLearningSourceService(_store, _clock);
        foreach (var invalid in new KnowledgeSourceVersion[][] { [], [_source, _source with { Version = 2 }],
            Enumerable.Range(1, 33).Select(_ => new KnowledgeSourceVersion(Guid.NewGuid(), 1)).ToArray() })
            await Assert.ThrowsAsync<AiServiceException>(() => service.PrepareAsync(_user, _session, ScopedLearningSourceKind.ClassShared, invalid, default));
        Assert.Equal(0, _store.Reads);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private sealed class Store : IScopedLearningSourceStore
    {
        private readonly Guid _org = Guid.NewGuid(), _member = Guid.NewGuid();
        public Guid Class { get; set; } = Guid.NewGuid();
        public DateTimeOffset SessionExpiry { get; set; } = DateTimeOffset.UnixEpoch.AddDays(1);
        public string Authorization { get; set; } = "a";
        public string Content { get; set; } = "b";
        public int Reads { get; private set; }

        public Task<ScopedSourceRead> ReadAsync(Guid user, Guid session, ScopedLearningSourceKind kind,
            ImmutableArray<KnowledgeSourceVersion> selection, CancellationToken ct)
        {
            Reads++;
            return Task.FromResult(new ScopedSourceRead(new(user, session, _org, _member, OrganizationRole.Teacher, Class, null, null),
                Authorization, Content, SessionExpiry, []));
        }
    }
}
