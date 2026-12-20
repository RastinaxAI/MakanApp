using MakanApp.Domain.Intelligence;
using MakanApp.Domain.Organization;

namespace MakanApp.Application.Ai;

// تصویر داخلی و لحظه‌ای است. هیچ‌یک از شناسه‌ها به‌تنهایی مجوز یا ورودی مدل نیستند.
public sealed record TrustedEducationalContext(Guid ClassId, Guid CourseId, Guid AcademicPeriodId,
    DateOnly StartsOn, DateOnly EndsOn, DateTime ObservedAtUtc)
{
    // مدل فعلی پایه و مقطع ساخت‌یافته ندارد. ترجیح کاربر و عنوان درس جایگزین آن‌ها نیستند.
    public int? GradeLevel => null;
    public string? EducationalStage => null;
}

public interface IEducationalContextReader
{
    Task<TrustedEducationalContext?> ReadAsync(Guid organization, Guid membership, OrganizationRole role,
        Guid classroom, Guid? learner, DateTime now, CancellationToken ct);
}

public sealed class TrustedEducationalContextResolver(AssistantContextResolver assistant, IAiScopeStore scopes,
    IEducationalContextReader reader, TimeProvider clock)
{
    // null یعنی زمینهٔ آموزشی قابل اثبات نیست. خطای مجوز در مسیر عادی احراز مجوز باقی می‌ماند.
    public async Task<TrustedEducationalContext?> ResolveAsync(Guid user, Guid session, CancellationToken ct)
    {
        var selection = await assistant.ReadAsync(user, session, ct);
        if (selection is not { Kind: AssistantDataContextKind.OrganizationClass, OrganizationId: Guid org,
            MembershipId: Guid membership, Role: OrganizationRole role, ClassId: Guid classroom }) return null;
        Guid? learner = role switch
        {
            OrganizationRole.Student => await scopes.GetActiveLearnerOrganizationPersonIdAsync(org, user, ct),
            OrganizationRole.Parent => selection.SubjectOrganizationPersonId,
            _ => null
        };
        if (role is OrganizationRole.Student or OrganizationRole.Parent && learner is null) return null;
        var snapshot = await reader.ReadAsync(org, membership, role, classroom, learner, clock.GetUtcNow().UtcDateTime, ct);
        if (snapshot is null || await assistant.ReadAsync(user, session, ct) != selection) return null;
        if (role == OrganizationRole.Student && await scopes.GetActiveLearnerOrganizationPersonIdAsync(org, user, ct) != learner)
            return null;
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return today >= snapshot.StartsOn && today <= snapshot.EndsOn ? snapshot : null;
    }
}
