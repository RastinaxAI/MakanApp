using MakanApp.Domain.Intelligence;
using System.Text.Json;
using MakanApp.Application.Organization;
using MakanApp.Application.Reports.Dashboards;
using MakanApp.Domain.Organization;

namespace MakanApp.Application.Ai;

public sealed class AiGenericChatContextBuilder(IAiScopeStore scopeStore, IStudentContextBuilder students,
    IParentChildContextBuilder parents, ITeacherClassContextBuilder teacherClasses,
    IManagerSchoolContextBuilder schools, IManagerClassContextBuilder managerClasses,
    IDashboardReadService dashboards, TimeProvider clock) : IAiGenericChatContextBuilder
{
    public async Task<AiAuthorizedContext> BuildAsync(AccessContext context, Guid? learnerId, CancellationToken ct)
    {
        if (context.WorkspaceType == WorkspaceType.Personal) return AiAuthorizedContext.Empty;
        if (context.WorkspaceType != WorkspaceType.Organization || context.OrganizationId is null || context.MembershipId is null ||
            context.ActiveRole is not (OrganizationRole.Student or OrganizationRole.Parent or OrganizationRole.Teacher or OrganizationRole.Manager) ||
            context.ActiveRole is OrganizationRole.Student or OrganizationRole.Parent && learnerId is null)
            throw AiContextAuthorization.NotAllowed();
        var classes = await scopeStore.GetAuthorizedChatClassesAsync(context, learnerId, null, AiContextLimits.Subjects, ct);
        if (context.AssistantClassId.HasValue && classes.Count != 1) throw AiContextAuthorization.NotAllowed();
        // عضو معتبرِ بدون دادهٔ آموزشی، مجوز تازه نمی‌گیرد و فقط بدون fact سازمانی گفتگو می‌کند.
        if (classes.Count == 0) return AiAuthorizedContext.Empty;
        var subjects = classes.Select(c => AiContextProjection.Item(("classId", c.ClassId.ToString("D")),
            ("title", AiContextProjection.Trim(c.ClassTitle, 200)), ("courseTitle", AiContextProjection.Trim(c.CourseTitle, 200)))).ToArray();
        if (context.ActiveRole == OrganizationRole.Student)
            return (await students.BuildAsync(context.UserId, context.SessionId, ct)).Data with { Subjects = subjects };
        if (context.ActiveRole == OrganizationRole.Parent)
            return (await parents.BuildAsync(context.UserId, context.SessionId, ct)).Data with { Subjects = subjects };
        if (context.AssistantClassId is Guid classId)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var homework = await scopeStore.GetPublishedChatAssignmentsAsync(context.OrganizationId.Value, classId, now, AiContextLimits.Assignments, ct);
            var exams = await scopeStore.GetPublishedChatExamsAsync(context.OrganizationId.Value, classId, now, AiContextLimits.Exams, ct);
            var assignments = homework.Select(h => AiContextProjection.Item(("assignmentId", h.AssignmentId.ToString("D")),
                ("classId", h.ClassId.ToString("D")), ("title", AiContextProjection.Trim(h.Title, 200)),
                ("dueAtUtc", h.DueAtUtc), ("status", h.Status), ("maxScore", h.MaxScore))).ToArray();
            var assessments = exams.Select(e => AiContextProjection.Item(("examId", e.ExamId.ToString("D")),
                ("classId", e.ClassId.ToString("D")), ("title", AiContextProjection.Trim(e.Title, 200)),
                ("availableFromUtc", e.AvailableFromUtc), ("availableUntilUtc", e.AvailableUntilUtc),
                ("status", e.Status), ("maxScore", e.MaxScore))).ToArray();
            if (context.ActiveRole == OrganizationRole.Teacher)
            {
                var data = (await teacherClasses.BuildAsync(context.UserId, context.SessionId, classId, ct)).Data;
                var publishedIds = homework.Select(h => h.AssignmentId.ToString("D")).Concat(exams.Select(e => e.ExamId.ToString("D"))).ToHashSet(StringComparer.Ordinal);
                var grades = data.Grades.Where(g => g.TryGetValue("assessmentId", out var id) && publishedIds.Contains(id.GetString()!))
                    .Select(g => {
                        var enriched = WithClass(g, classId).ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
                        var id = Guid.Parse(g["assessmentId"].GetString()!);
                        var title = homework.FirstOrDefault(x => x.AssignmentId == id)?.Title ?? exams.FirstOrDefault(x => x.ExamId == id)?.Title;
                        if (title is not null) enriched["title"] = JsonSerializer.SerializeToElement(AiContextProjection.Trim(title, 200));
                        return (IReadOnlyDictionary<string, JsonElement>)enriched;
                    }).Take(AiContextLimits.Grades).ToArray();
                return new(subjects, grades, assignments, assessments,
                    Metric(classId, data.Aggregates).Concat(data.Activity.Select(a => WithClass(a, classId))).Take(AiContextLimits.Activity).ToArray());
            }
            var manager = (await managerClasses.BuildAsync(context.UserId, context.SessionId, classId, ct)).Data;
            return new(subjects, manager.Grades.Take(AiContextLimits.Grades).ToArray(), assignments, assessments,
                Metric(classId, manager.Aggregates).Concat(manager.Activity).Take(AiContextLimits.Activity).ToArray());
        }
        if (context.ActiveRole == OrganizationRole.Teacher)
        {
            var data = await dashboards.ReadTeacherAsync(context, clock.GetUtcNow().UtcDateTime, ct);
            var ids = classes.Select(c => c.ClassId).ToHashSet();
            var activity = data.AssignedClasses.Where(c => ids.Contains(c.ClassId)).Select(c => AiContextProjection.Item(
                ("type", "ClassSummary"), ("classId", c.ClassId.ToString("D")), ("activeLearnerCount", c.ActiveLearnerCount)))
                .Concat(data.UpcomingSessions.Where(s => ids.Contains(s.ClassId)).Select(s => AiContextProjection.Item(
                    ("type", "UpcomingSession"), ("classId", s.ClassId.ToString("D")), ("title", AiContextProjection.Trim(s.Title, 200)),
                    ("status", s.Status.ToString()), ("occurredAtUtc", s.StartUtc)))).Take(AiContextLimits.Activity).ToArray();
            return new(subjects, [], [], [], activity);
        }
        var school = (await schools.BuildAsync(context.UserId, context.SessionId, ct)).Data;
        return new(subjects, [], [], [], Metric(null, school.Aggregates).Concat(school.Activity).Take(AiContextLimits.Activity).ToArray());
    }

    public async Task ReauthorizeAsync(AccessContext context, Guid? learnerId, AiChatAuthorizedContext snapshot, CancellationToken ct)
    {
        var ids = AiContextProjection.ClassIds(snapshot).ToArray();
        if (context.WorkspaceType == WorkspaceType.Personal)
        {
            if (ids.Length != 0 || snapshot.Subjects.Count + snapshot.Grades.Count + snapshot.Homeworks.Count + snapshot.Exams.Count + snapshot.Activity.Count != 0)
                throw AiContextAuthorization.NotAllowed();
            return;
        }
        await ReauthorizeHistoryAsync(context, learnerId, ids, ct);
    }

    public async Task ReauthorizeHistoryAsync(AccessContext context, Guid? learnerId, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return;
        if (ids.Contains(Guid.Empty) || ids.Count > AiConversation.MaximumEducationalClasses) throw AiContextAuthorization.NotAllowed();
        var current = await scopeStore.GetAuthorizedChatClassesAsync(context, learnerId, ids, ids.Count, ct);
        if (!ids.ToHashSet().SetEquals(current.Select(c => c.ClassId))) throw AiContextAuthorization.NotAllowed();
    }

    private static IReadOnlyDictionary<string, JsonElement> WithClass(IReadOnlyDictionary<string, JsonElement> item, Guid classId)
    {
        var result = item.ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
        result["classId"] = JsonSerializer.SerializeToElement(classId.ToString("D"));
        return result;
    }
    private static IReadOnlyCollection<IReadOnlyDictionary<string, JsonElement>> Metric(Guid? classId, object? metrics) =>
        metrics is null ? [] : [AiContextProjection.Item(("type", "EducationalSummary"), ("classId", classId?.ToString("D")), ("metrics", metrics))];
}
