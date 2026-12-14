using MakanApp.Domain.Academic;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Storage;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Knowledge;

internal static class EducationalSourceAllocationQuery
{
    internal static IQueryable<Class> ActiveClasses(MakanDbContext db, Guid organizationId) =>
        db.Classes.AsNoTracking().Where(c => c.OrganizationId == organizationId &&
            c.Status == ClassStatus.Active && c.EndedAtUtc == null &&
            db.Courses.Any(course => course.OrganizationId == organizationId && course.Id == c.CourseId &&
                course.Status == CourseStatus.Active) &&
            db.AcademicPeriods.Any(period => period.OrganizationId == organizationId && period.Id == c.AcademicPeriodId &&
                period.Status == AcademicPeriodStatus.Active));

    internal static IQueryable<EducationalSourceVersion> ApprovedVersions(MakanDbContext db, Guid organizationId) =>
        from version in db.EducationalSourceVersions.AsNoTracking()
        join file in db.FileAssets.AsNoTracking() on version.FileAssetId equals file.Id
        where version.PublicationStatus == SourcePublicationStatus.Published &&
            version.PublishedAtUtc != null && version.SafetyStatus == SourceSafetyStatus.FileValidated &&
            file.OrganizationId == organizationId && file.Status == FileAssetStatus.Ready &&
            file.PersonalClassId == null && file.UploadedByUserId == version.CreatedByUserId
        select version;

    internal static IQueryable<EducationalSourceAllocation> ActiveClassGrants(MakanDbContext db, Guid organizationId)
    {
        var classes = ActiveClasses(db, organizationId);
        var versions = ApprovedVersions(db, organizationId);
        return db.EducationalSourceAllocations.AsNoTracking().Where(a =>
            a.OrganizationId == organizationId && a.ClassId != null && a.RevokedAtUtc == null &&
            classes.Any(c => c.Id == a.ClassId) &&
            db.EducationalSources.Any(s => s.Id == a.SourceId && s.OrganizationId == a.OrganizationId &&
                (s.Scope == EducationalSourceScope.Class || s.Scope == EducationalSourceScope.Organization) &&
                s.Status == EducationalSourceStatus.Active && s.PublishedVersion == a.SourceVersion) &&
            versions.Any(v => v.SourceId == a.SourceId && v.Number == a.SourceVersion));
    }
}
