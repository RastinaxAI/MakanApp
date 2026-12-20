using System.Net;
using System.Net.Http.Headers;
using MakanApp.Application.Ai;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Commerce;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Ai;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Theory]
    [InlineData(OrganizationRole.Teacher, false)]
    [InlineData(OrganizationRole.Teacher, true)]
    [InlineData(OrganizationRole.Student, false)]
    [InlineData(OrganizationRole.Student, true)]
    public async Task PrivateScopedExchangeRequiresClasslessCurrentOwner(OrganizationRole role, bool stream)
    {
        using var school = await CreateOfficialScenarioAsync(false);
        var teacher = role == OrganizationRole.Teacher;
        var actor = teacher ? school.Teacher : school.Student;
        var user = teacher ? school.TeacherId : school.StudentId;
        var kind = teacher ? ScopedLearningSourceKind.TeacherPrivate : ScopedLearningSourceKind.StudentPersonal;
        await SourceContract(SubscriptionOwner.Individual(user), 10);
        var file = await SourceUpload(actor, true);
        var command = SourceCommand(EducationalSourceScope.Personal, file.Id) with
        {
            PrivateKind = teacher ? PrivateLearningKind.TeacherPrivate : PrivateLearningKind.StudentPersonal
        };
        var source = await SourcePublish(actor, await SourceCreate(actor, command));
        var selection = new[] { new KnowledgeSourceVersion(source.SourceId, 1) };
        var (session, member) = await SelectScopedClass(actor, user, school.OrganizationId, role, school.ClassId);
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ScopedLearningSourceService>();
        var peer = new PrivateSourceObservation();
        var wire = new ScopedWireClient(service, peer);
        Task Select(Guid? classroom) => SelectScopedContext(actor, user, school.OrganizationId, role, classroom);
        async Task<List<string>> Exchange()
        {
            var states = new List<string>();
            await foreach (var frame in wire.ExchangeAsync(user, session, kind, selection, "آزمون", stream, default))
                states.Add(frame.State);
            return states;
        }
        async Task ExpectDenied(Func<Task> run)
        {
            var error = await Assert.ThrowsAsync<AiServiceException>(run);
            Assert.Equal(AiSourceErrorCodes.NotAllowed, error.Code);
        }

        await ExpectDenied(() => service.PrepareAsync(user, session, kind, selection, default));
        await ExpectDenied(Exchange);
        Assert.Empty(peer.Frames);
        Assert.Equal(0, peer.Starts);

        await Select(null);
        var snapshot = await service.PrepareAsync(user, session, kind, selection, default);
        Assert.Null(snapshot.Read.Principal.ClassId);
        Assert.Equal(user, snapshot.Read.Principal.UserId);
        Assert.Equal(member, snapshot.Read.Principal.MembershipId);
        Assert.Equal(stream ? new[] { "delta", "done" } : new[] { "done" }, await Exchange());
        Assert.Equal(1, peer.Starts);
        Assert.Equal(stream ? new[] { "prepare", "consume", "next" } : new[] { "prepare", "consume" }, peer.Frames);

        peer.Frames.Clear();
        peer.AfterPrepare = () => Select(school.ClassId);
        await ExpectDenied(Exchange);
        Assert.Equal(new[] { "prepare" }, peer.Frames);
        Assert.Equal(1, peer.Starts);
        await ExpectDenied(() => service.RevalidateAsync(user, session, snapshot, default));

        if (stream)
        {
            await Select(null);
            peer.AfterPrepare = null;
            peer.Frames.Clear();
            await using var cursor = wire.ExchangeAsync(user, session, kind, selection, "آزمون", true, default).GetAsyncEnumerator();
            Assert.True(await cursor.MoveNextAsync());
            Assert.Equal("delta", cursor.Current.State);
            await Select(school.ClassId);
            await ExpectDenied(async () => { await cursor.MoveNextAsync(); });
            Assert.Equal(new[] { "prepare", "consume" }, peer.Frames);
            Assert.Equal(2, peer.Starts);
        }

        using var foreign = factory.CreateClient();
        var other = await CreateMessagingUserAsync(foreign);
        await factory.CreateMembershipAsync(other.UserId, school.OrganizationId, role);
        var (foreignSession, _) = await SelectScopedContext(foreign, other.UserId, school.OrganizationId, role, null);
        await ExpectDenied(() => service.PrepareAsync(other.UserId, foreignSession, kind, selection, default));

        var otherOrg = await factory.CreateOrganizationAsync(NewOrganizationName());
        await factory.CreateMembershipAsync(user, otherOrg, role);
        await SelectScopedContext(actor, user, otherOrg, role, null);
        await ExpectDenied(() => service.PrepareAsync(user, session, kind, selection, default));
        await Select(null);
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        (await db.Memberships.SingleAsync(m => m.Id == member)).End(factory.Clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync();
        int calls = peer.Frames.Count;
        await Assert.ThrowsAsync<AiServiceException>(() => Exchange());
        Assert.Equal(calls, peer.Frames.Count);
    }

    private sealed class PrivateSourceObservation : IScopedWireEndpoint
    {
        public bool Ready => true;
        public List<string> Frames { get; } = [];
        public int Starts { get; private set; }
        public Func<Task>? AfterPrepare { get; set; }
        public async Task<HttpResponseMessage> PostAsync(ReadOnlyMemory<byte> json, CancellationToken ct)
        {
            var request = ScopedWireContract.Decode<ScopedWireRequest>(json.ToArray());
            var binding = request.Binding;
            Frames.Add(binding.Operation);
            Assert.Null(request.Authority.Principal.SelectedClassId);
            var source = Assert.Single(request.Authority.Publications);
            var file = source.Versions[^1];
            var evidence = new WireEvidence(source.SourceId, source.PublishedVersion, file.FileId, file.Sha256,
                "index", file.Sha256, "chunk", file.Sha256, 1, false);
            var state = "ready";
            if (binding.Operation == "prepare")
            {
                if (AfterPrepare is not null) await AfterPrepare();
            }
            else
            {
                if (binding.Operation == "consume") Starts++;
                state = binding.Mode == "stream" && binding.Operation == "consume" ? "delta" : "done";
            }
            var reply = new ScopedWireResponse(binding, state, state == "ready" ? null : "نمونه", [evidence]);
            var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(reply, new System.Text.Json.JsonSerializerOptions
            {
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower
            });
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes)
                { Headers = { ContentType = new MediaTypeHeaderValue("application/json") } } };
        }
    }
}
