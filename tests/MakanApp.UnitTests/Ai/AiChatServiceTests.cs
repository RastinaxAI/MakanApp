using MakanApp.Application.Ai;
using MakanApp.Application.Organization;
using MakanApp.Domain.Organization;
using Xunit;

namespace MakanApp.UnitTests.Ai;

public sealed class AiChatServiceTests
{
    public static TheoryData<OrganizationRole> AllowedRoles => new()
    {
        OrganizationRole.Student,
        OrganizationRole.Parent,
        OrganizationRole.Teacher,
        OrganizationRole.Manager
    };

    [Theory]
    [MemberData(nameof(AllowedRoles))]
    public async Task ChatAsync_UsesServerResolvedRoleAndOrganization(OrganizationRole role)
    {
        var childId = role == OrganizationRole.Parent ? Guid.NewGuid() : (Guid?)null;
        var context = OrganizationContext(role, childId);
        var resolver = new StubContextResolver(context);
        var scopeStore = new StubScopeStore { LearnerId = Guid.NewGuid() };
        var client = new RecordingClient();
        var service = new AiChatService(resolver, scopeStore, client, new NoSourceSelection(), new DirectInvocation(), new MemoryAiConversations(), new FixtureEducationalContext());

        var result = await service.ChatAsync(
            context.UserId,
            context.SessionId,
            "corr-1",
            new SendAiChatCommand("  پرسش  ", null),
            CancellationToken.None);

        Assert.Equal("پاسخ", result.Answer.Text);
        Assert.NotNull(client.Request);
        Assert.Equal(role.ToString(), client.Request!.Actor.Role);
        Assert.Equal(context.UserId.ToString("D"), client.Request.Actor.UserId);
        Assert.Equal(context.OrganizationId!.Value.ToString("D"), client.Request.Scope.OrganizationId);
        Assert.Equal(context.OrganizationId.Value.ToString("D"), client.Request.Scope.SchoolId);
        Assert.Equal("پرسش", client.Request.Message.Text);
        var subject = Assert.Single(client.Request.Context.Subjects);
        Assert.Equal(FixtureEducationalContext.ClassId.ToString("D"), subject["classId"].GetString());
        Assert.Equal("کلاس مجاز آزمایشی", subject["title"].GetString());
        Assert.Null(client.Request.Scope.ClassId);
        var expectedLearner = role == OrganizationRole.Student ? scopeStore.LearnerId : childId;
        Assert.Equal(expectedLearner?.ToString("D"), client.Request.Scope.StudentId);
    }

    [Fact]
    public async Task ChatAsync_PersonalWorkspaceWithDifferentActor_IsDeniedBeforeClientCall()
    {
        var context = new AccessContext(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), WorkspaceType.Personal,
            null, null, null, null);
        var client = new RecordingClient();
        var service = new AiChatService(
            new StubContextResolver(context),
            new StubScopeStore(),
            client, new NoSourceSelection(), new DirectInvocation(), new MemoryAiConversations(), new FixtureEducationalContext());

        var error = await Assert.ThrowsAsync<AiServiceException>(() => service.ChatAsync(
            context.UserId,
            context.SessionId,
            "corr-1",
            new SendAiChatCommand("پرسش", null),
            CancellationToken.None));

        Assert.Equal(AiServiceErrorCodes.ContextNotAllowed, error.Code);
        Assert.Null(client.Request);
    }

    [Fact]
    public async Task ChatAsync_OrdinaryPersonalAccount_UsesOfficialPersonalActorWithoutSchoolScope()
    {
        var user = Guid.NewGuid();
        var context = new AccessContext(user, user, Guid.NewGuid(), WorkspaceType.Personal, null, null, null, null);
        var client = new RecordingClient();
        var service = new AiChatService(new StubContextResolver(context), new StubScopeStore(), client,
            new NoSourceSelection(), new DirectInvocation(), new MemoryAiConversations(), new FixtureEducationalContext());

        var result = await service.ChatAsync(user, context.SessionId,
            "personal-contract", new SendAiChatCommand("پرسش شخصی", null), default);

        Assert.Equal("پاسخ", result.Answer.Text);
        Assert.Equal(new AiActor(user.ToString("D"), "Personal"), client.Request!.Actor);
        Assert.Equal(new AiScope(null, null, null, null), client.Request.Scope);
        Assert.Empty(client.Request.Context.Subjects);
        Assert.Empty(client.Request.Context.Grades);
        Assert.Null(client.Request.Context.AssistantProfile);
    }

    [Fact]
    public async Task ChatAsync_StudentWithoutActiveOrganizationPerson_IsDenied()
    {
        var context = OrganizationContext(OrganizationRole.Student);
        var client = new RecordingClient();
        var service = new AiChatService(
            new StubContextResolver(context),
            new StubScopeStore(),
            client, new NoSourceSelection(), new DirectInvocation(), new MemoryAiConversations(), new FixtureEducationalContext());

        var error = await Assert.ThrowsAsync<AiServiceException>(() => service.ChatAsync(
            context.UserId,
            context.SessionId,
            "corr-1",
            new SendAiChatCommand("پرسش", null),
            CancellationToken.None));

        Assert.Equal(AiServiceErrorCodes.ContextNotAllowed, error.Code);
        Assert.Null(client.Request);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ChatAsync_InvalidMessage_IsRejected(string message)
    {
        var context = OrganizationContext(OrganizationRole.Manager);
        var client = new RecordingClient();
        var service = new AiChatService(
            new StubContextResolver(context),
            new StubScopeStore(),
            client, new NoSourceSelection(), new DirectInvocation(), new MemoryAiConversations(), new FixtureEducationalContext());

        var error = await Assert.ThrowsAsync<AiServiceException>(() => service.ChatAsync(
            context.UserId,
            context.SessionId,
            "corr-1",
            new SendAiChatCommand(message, null),
            CancellationToken.None));

        Assert.Equal(AiServiceErrorCodes.InvalidRequest, error.Code);
        Assert.Null(client.Request);
    }

    [Fact]
    public async Task ChatAsync_ClassSwitchAfterProviderIsDeniedEvenWhenClassIsHiddenFromJson()
    {
        var context = OrganizationContext(OrganizationRole.Teacher) with { AssistantClassId = Guid.NewGuid() };
        var resolver = new StubContextResolver(context);
        var client = new RecordingClient { AfterResponse = () => resolver.Current = context with { AssistantClassId = Guid.NewGuid() } };
        var service = new AiChatService(resolver, new StubScopeStore(), client, new NoSourceSelection(), new DirectInvocation(), new MemoryAiConversations(), new FixtureEducationalContext());
        var error = await Assert.ThrowsAsync<AiServiceException>(() => service.ChatAsync(context.UserId, context.SessionId,
            "class-context-race", new SendAiChatCommand("private class question", null), default));
        Assert.Equal(AiServiceErrorCodes.ContextNotAllowed, error.Code);
        Assert.NotNull(client.Request);
    }

    private static AccessContext OrganizationContext(
        OrganizationRole role,
        Guid? subjectId = null) => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        WorkspaceType.Organization,
        Guid.NewGuid(),
        Guid.NewGuid(),
        role,
        subjectId);

    private sealed class StubContextResolver(AccessContext context) : IAccessContextResolver
    {
        public AccessContext Current { get; set; } = context;
        public Task<AccessContext> ResolveAsync(
            Guid userId,
            Guid sessionId,
            CancellationToken cancellationToken) => Task.FromResult(Current);
    }

    private sealed class FixtureEducationalContext : IAiGenericChatContextBuilder
    {
        public static readonly Guid ClassId = Guid.Parse("c5c6e7d8-13b1-4f3f-a312-62249e0ee603");
        public Task<AiAuthorizedContext> BuildAsync(AccessContext context, Guid? learnerId, CancellationToken ct) =>
            Task.FromResult(new AiAuthorizedContext([new Dictionary<string, System.Text.Json.JsonElement> {
                ["classId"] = System.Text.Json.JsonSerializer.SerializeToElement(ClassId.ToString("D")),
                ["title"] = System.Text.Json.JsonSerializer.SerializeToElement("کلاس مجاز آزمایشی") }], [], [], [], []));
        public Task ReauthorizeAsync(AccessContext context, Guid? learnerId, AiChatAuthorizedContext snapshot, CancellationToken ct) => Task.CompletedTask;
        public Task ReauthorizeHistoryAsync(AccessContext context, Guid? learnerId, IReadOnlyCollection<Guid> ids, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class StubScopeStore : IAiScopeStore
    {
        public Task<IReadOnlyCollection<AiLearnerClassScope>> GetAuthorizedChatClassesAsync(AccessContext context, Guid? learnerId, IReadOnlyCollection<Guid>? classIds, int maximumCount, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<AiLearnerClassScope>>([]);
        public Task<IReadOnlyCollection<AiChatPublishedAssignment>> GetPublishedChatAssignmentsAsync(Guid organizationId, Guid classId, DateTime nowUtc, int maximumCount, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<AiChatPublishedAssignment>>([]);
        public Task<IReadOnlyCollection<AiChatPublishedExam>> GetPublishedChatExamsAsync(Guid organizationId, Guid classId, DateTime nowUtc, int maximumCount, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<AiChatPublishedExam>>([]);

        public Guid? LearnerId { get; init; }

        public Task<Guid?> GetActiveLearnerOrganizationPersonIdAsync(
            Guid organizationId,
            Guid userId,
            CancellationToken cancellationToken) => Task.FromResult(LearnerId);

        public Task<AiSelectedHomework?> GetPublishedHomeworkAsync(Guid organizationId, Guid learnerOrganizationPersonId, Guid assignmentId, CancellationToken cancellationToken) => Task.FromResult<AiSelectedHomework?>(null);
        public Task<AiSelectedExam?> GetPublishedExamAsync(Guid organizationId, Guid learnerOrganizationPersonId, Guid examId, CancellationToken cancellationToken) => Task.FromResult<AiSelectedExam?>(null);
        public Task<AiLearnerClassScope?> GetActiveLearnerClassAsync(Guid organizationId, Guid learnerOrganizationPersonId, Guid classId, CancellationToken cancellationToken) => Task.FromResult<AiLearnerClassScope?>(null);
        public Task<IReadOnlyCollection<AiLearnerClassScope>> GetActiveLearnerClassesAsync(Guid organizationId, Guid learnerOrganizationPersonId, int maximumCount, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<AiLearnerClassScope>>([]);
    }

    private sealed class RecordingClient : IAiServiceClient
    {
        public Action? AfterResponse { get; init; }
        public IAsyncEnumerable<AiChatStreamEvent> StreamChatAsync(AiChatRequest request, CancellationToken ct) => throw new NotSupportedException();
        public AiChatRequest? Request { get; private set; }

        public Task<AiChatResponse> ChatAsync(
            AiChatRequest request,
            CancellationToken cancellationToken)
        {
            Request = request;
            AfterResponse?.Invoke();
            return Task.FromResult(new AiChatResponse(
                request.RequestId,
                request.CorrelationId,
                request.ConversationId,
                new AiMessage("پاسخ"),
                [],
                [],
                [],
                [],
                new AiResponseMetadata("test", 1)));
        }

        public Task<AiStudentAnalysisResponse> AnalyzeStudentAsync(AiStudentAnalysisRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<AiStudyPlanResponse> CreateStudyPlanAsync(AiStudyPlanRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<AiHomeworkExplanationResponse> ExplainHomeworkAsync(AiHomeworkExplanationRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<AiExamPreparationResponse> PrepareExamAsync(AiExamPreparationRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<AiParentChildSummaryResponse> SummarizeChildAsync(AiParentChildSummaryRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<AiRoleInsightResponse> SummarizeTeacherClassAsync(AiTeacherClassSummaryRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<AiRoleInsightResponse> GetTeacherStudentInsightAsync(AiTeacherStudentInsightRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<AiActivitySuggestionsResponse> SuggestTeacherActivitiesAsync(AiTeacherActivitySuggestionsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<AiRoleInsightResponse> SummarizeManagerSchoolAsync(AiManagerSchoolSummaryRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<AiRoleInsightResponse> GetManagerClassInsightAsync(AiManagerClassInsightRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<AiRoleInsightResponse> GetManagerStudentInsightAsync(AiManagerStudentInsightRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
    private sealed class NoSourceSelection : IAiChatSources
    {
        public Task ReauthorizeSelectionAsync(AiChatSourcePlan plan, CancellationToken ct) => Task.CompletedTask;
        public Task<AiChatSourcePlan> PrepareAsync(Guid u, Guid s, Guid operation, byte[] hash, SendAiChatCommand command,
            MakanApp.Domain.Commerce.AiPayerSelection? payer, CancellationToken ct)
        { Assert.Empty(command.SelectedSourceIds ?? []); return Task.FromResult(new AiChatSourcePlan(AiChatMode.General, AiSourceIntent.General, null)); }
        public Task ReauthorizeHistoryAsync(Guid u, Guid s, IReadOnlyList<MakanApp.Domain.Intelligence.AiConversationSourcePin> pins,
            MakanApp.Domain.Commerce.AiPayerSelection? payer, CancellationToken ct) => Task.CompletedTask;
        public Task<AiChatSourceAnswer> AnswerAsync(AiChatSourcePlan plan, string query, string request, string correlation, bool streaming, CancellationToken ct) =>
            Task.FromResult(new AiChatSourceAnswer(null, new(AiChatProvenanceKind.General)));
    }

    private sealed class DirectInvocation : IAiInvocationExecutor
    {
        public Task<TResponse> ExecuteAsync<TRequest,TResponse>(Guid u, Guid session, TRequest request,
            Func<TRequest,CancellationToken,Task<TResponse>> invoke, Func<CancellationToken,Task> reauthorize,
            AiInvocationOptions? options, CancellationToken ct) where TRequest:IAiInvocationRequest where TResponse:class => invoke(request,ct);
        public IAsyncEnumerable<AiChatStreamEvent> ExecuteStreamAsync<TRequest>(Guid u, Guid s, TRequest request,
            Func<TRequest,CancellationToken,IAsyncEnumerable<AiChatStreamEvent>> invoke, Func<CancellationToken,Task> authorize,
            AiInvocationOptions? options, CancellationToken ct) where TRequest:IAiInvocationRequest => invoke(request, ct);
    }

}
