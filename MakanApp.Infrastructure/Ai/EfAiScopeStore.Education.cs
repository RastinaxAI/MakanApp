using MakanApp.Application.Ai;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Ai;

public sealed partial class EfAiScopeStore : IEducationalContextReader
{
    async Task<TrustedEducationalContext?> IEducationalContextReader.ReadAsync(Guid organization, Guid membership,
        OrganizationRole role, Guid classroom, Guid? learner, DateTime now, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(now);
        var classes = AuthorizedClasses(organization, membership, role, learner, now)
            .Where(c => c.Id == classroom && c.ActivatedAtUtc <= now);
        var rows = await (from c in classes
            join p in dbContext.AcademicPeriods on new { c.OrganizationId, Id = c.AcademicPeriodId } equals new { p.OrganizationId, p.Id }
            join course in dbContext.Courses on new { c.OrganizationId, Id = c.CourseId } equals new { course.OrganizationId, course.Id }
            where course.Status == CourseStatus.Active && p.Status == AcademicPeriodStatus.Active &&
                p.StartDate <= today && p.EndDate >= today
            select new TrustedEducationalContext(c.Id, course.Id, p.Id, p.StartDate, p.EndDate, now)).Take(2).ToListAsync(ct);
        return rows.Count == 1 ? rows[0] : null;
    }
}
