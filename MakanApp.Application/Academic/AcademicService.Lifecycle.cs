using MakanApp.Application.Organization;
using MakanApp.Domain.Academic;

namespace MakanApp.Application.Academic;

public sealed partial class AcademicService
{
    public async Task<AcademicPeriodResult> GetPeriodAsync(Guid userId, Guid sessionId, Guid periodId, CancellationToken ct)
    {
        var scope = await GetManagerContextAsync(userId, sessionId, ct);
        return ToResult(await RequirePeriodAsync(scope.OrganizationId!.Value, periodId, ct));
    }

    public async Task<AcademicPeriodResult> UpdatePeriodAsync(Guid userId, Guid sessionId, Guid periodId,
        UpdateAcademicPeriodCommand command, CancellationToken ct)
    {
        var scope = await GetManagerContextAsync(userId, sessionId, ct);
        await using var tx = await store.BeginSerializableTransactionAsync(ct);
        await store.EnsureManagerForUpdateAsync(scope, ct);
        var period = await RequirePeriodAsync(scope.OrganizationId!.Value, periodId, ct);
        CheckVersion(period.RowVersion, command.ExpectedVersion, AcademicErrorCodes.AcademicPeriodInvalid);
        if (!period.IsActive) throw new AcademicException(AcademicLifecycleErrorCodes.PeriodClosed, "ترم بسته قابل ویرایش نیست.");
        if (command.EndDate <= command.StartDate)
            throw new AcademicException(AcademicErrorCodes.AcademicPeriodInvalid, "تاریخ پایان باید بعد از تاریخ شروع باشد.");
        if ((period.StartDate != command.StartDate || period.EndDate != command.EndDate) &&
            await store.IsOutsidePeriodRangeAsync(period, command.StartDate, command.EndDate, ct))
            throw new AcademicException(AcademicLifecycleErrorCodes.PeriodDateConflict, "بازهٔ جدید ترم، زمان یک برنامه، جلسه، تکلیف یا آزمون وابسته را پوشش نمی‌دهد.");
        try { period.UpdateDetails(command.Title, command.StartDate, command.EndDate, command.Description); }
        catch (ArgumentException e) { throw new AcademicException(AcademicErrorCodes.AcademicPeriodInvalid, e.Message); }
        await store.AuditLifecycleAsync(scope, "organization.period.update", "AcademicPeriod", period.Id,
            "ویرایش مشخصات ترم", "action=metadata", UtcNow(), ct);
        await store.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToResult(period);
    }

    public async Task<AcademicPeriodResult> ClosePeriodAsync(Guid userId, Guid sessionId, Guid periodId,
        AcademicLifecycleCommand command, CancellationToken ct)
    {
        var scope = await GetManagerContextAsync(userId, sessionId, ct);
        var organizationId = scope.OrganizationId!.Value;
        var reason = SchoolOnboardingValidation.Reason(command.Reason);
        await using var tx = await store.BeginSerializableTransactionAsync(ct);
        await store.EnsureManagerForUpdateAsync(scope, ct);
        var period = await RequirePeriodAsync(organizationId, periodId, ct);
        CheckVersion(period.RowVersion, command.ExpectedVersion, AcademicErrorCodes.AcademicPeriodInvalid);
        if (period.IsActive)
        {
            if (await store.HasUnresolvedClassesAsync(organizationId, periodId, null, ct))
                throw new AcademicException(AcademicLifecycleErrorCodes.PeriodHasUnresolvedClasses, "ابتدا کلاس‌های فعال یا پیش‌نویس این ترم را تعیین تکلیف کنید.");
            period.Close();
            await store.AuditLifecycleAsync(scope, "organization.period.close", "AcademicPeriod", period.Id,
                reason, "status=Closed", UtcNow(), ct);
            await store.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return ToResult(period);
    }

    public async Task<CourseResult> GetCourseDetailsAsync(Guid userId, Guid sessionId, Guid courseId, CancellationToken ct)
    {
        var scope = await GetManagerContextAsync(userId, sessionId, ct);
        return ToResult(await RequireCourseAsync(scope.OrganizationId!.Value, courseId, ct));
    }

    public async Task<CourseResult> UpdateCourseAsync(Guid userId, Guid sessionId, Guid courseId, UpdateCourseCommand command, CancellationToken ct)
    {
        var scope = await GetManagerContextAsync(userId, sessionId, ct);
        await using var tx = await store.BeginSerializableTransactionAsync(ct);
        await store.EnsureManagerForUpdateAsync(scope, ct);
        var course = await RequireCourseAsync(scope.OrganizationId!.Value, courseId, ct);
        CheckVersion(course.RowVersion, command.ExpectedVersion, AcademicErrorCodes.CourseInvalid);
        if (!course.IsActive) throw new AcademicException(AcademicLifecycleErrorCodes.CourseArchived, "درس بایگانی‌شده قابل ویرایش نیست.");
        try { course.UpdateDetails(command.Title, command.Description); }
        catch (ArgumentException e) { throw new AcademicException(AcademicErrorCodes.CourseInvalid, e.Message); }
        await store.AuditLifecycleAsync(scope, "organization.course.update", "Course", course.Id,
            "ویرایش مشخصات درس", "action=metadata", UtcNow(), ct);
        await store.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToResult(course);
    }

    public async Task<CourseResult> ArchiveCourseAsync(Guid userId, Guid sessionId, Guid courseId,
        AcademicLifecycleCommand command, CancellationToken ct)
    {
        var scope = await GetManagerContextAsync(userId, sessionId, ct);
        var organizationId = scope.OrganizationId!.Value;
        var reason = SchoolOnboardingValidation.Reason(command.Reason);
        await using var tx = await store.BeginSerializableTransactionAsync(ct);
        await store.EnsureManagerForUpdateAsync(scope, ct);
        var course = await RequireCourseAsync(organizationId, courseId, ct);
        CheckVersion(course.RowVersion, command.ExpectedVersion, AcademicErrorCodes.CourseInvalid);
        if (course.IsActive)
        {
            if (await store.HasUnresolvedClassesAsync(organizationId, null, courseId, ct))
                throw new AcademicException(AcademicLifecycleErrorCodes.CourseHasUnresolvedClasses, "ابتدا کلاس‌های فعال یا پیش‌نویس این درس را تعیین تکلیف کنید.");
            var now = UtcNow();
            EnsureClosureAllowed(await store.GetClassClosureBlockerAsync(organizationId, null, courseId, now, false, ct));
            course.Archive();
            await store.AuditLifecycleAsync(scope, "organization.course.archive", "Course", course.Id,
                reason, "status=Archived", now, ct);
            await store.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return ToResult(course);
    }

    public async Task<ClassResult> ChangeClassLifecycleAsync(Guid userId, Guid sessionId, Guid classId,
        AcademicLifecycleCommand command, bool archive, CancellationToken ct)
    {
        var scope = await GetManagerContextAsync(userId, sessionId, ct);
        var organizationId = scope.OrganizationId!.Value;
        var reason = SchoolOnboardingValidation.Reason(command.Reason);
        await using var tx = await store.BeginSerializableTransactionAsync(ct);
        await store.EnsureManagerForUpdateAsync(scope, ct);
        var classroom = await store.GetClassForUpdateAsync(organizationId, classId, ct) ?? throw ClassNotFound();
        CheckVersion(classroom.RowVersion, command.ExpectedVersion);
        var target = archive ? ClassStatus.Archived : ClassStatus.Completed;
        if (classroom.Status != target)
        {
            if (archive ? !classroom.CanArchiveFromLifecycle : !classroom.IsActive)
                throw new AcademicException(AcademicLifecycleErrorCodes.ClassLifecycleConflict,
                    "تکمیل فقط برای کلاس فعال و بایگانی فقط برای کلاس تکمیل‌شده یا پیش‌نویس مجاز است.");
            var now = UtcNow();
            EnsureClosureAllowed(await store.GetClassClosureBlockerAsync(organizationId, classroom.Id, null, now, archive, ct));
            if (archive) classroom.Archive(now);
            else classroom.Complete(now);
            await store.AuditLifecycleAsync(scope, archive ? "organization.class.archive" : "organization.class.complete",
                "Class", classroom.Id, reason, $"status={classroom.Status}", now, ct);
            await store.SaveChangesAsync(ct);
        }
        var period = await RequirePeriodAsync(organizationId, classroom.AcademicPeriodId, ct);
        var course = await RequireCourseAsync(organizationId, classroom.CourseId, ct);
        await tx.CommitAsync(ct);
        return ToResult(classroom, period.Title, course.Title);
    }

    private async Task<AcademicPeriod> RequirePeriodAsync(Guid org, Guid id, CancellationToken ct) =>
        await store.GetAcademicPeriodAsync(org, id, ct) ??
            throw NotFound(AcademicErrorCodes.AcademicPeriodNotFound, "ترم در دسترس نیست.");

    private async Task<Course> RequireCourseAsync(Guid org, Guid id, CancellationToken ct) =>
        await store.GetCourseAsync(org, id, ct) ??
            throw NotFound(AcademicErrorCodes.CourseNotFound, "درس در دسترس نیست.");

    private static void EnsureClosureAllowed(string? blocker)
    {
        if (blocker is null) return;
        throw new AcademicException(blocker, blocker switch
        {
            AcademicLifecycleErrorCodes.ClassHasExamAttempts => "ابتدا تلاش‌های جاری آزمون را تعیین تکلیف کنید.",
            AcademicLifecycleErrorCodes.ClassHasOpenExams => "پنجرهٔ شروع آزمون منتشرشده هنوز باز است.",
            AcademicLifecycleErrorCodes.ClassHasOpenAssignments => "مهلت تحویل تکلیف منتشرشده هنوز باز است.",
            AcademicLifecycleErrorCodes.ClassHasScheduledSessions => "ابتدا جلسه‌های با وضعیت برنامه‌ریزی‌شده را لغو یا تکمیل کنید.",
            _ => "تصحیح و انتشار نتیجهٔ تلاش‌های قبلی را تکمیل کنید."
        });
    }
}
