using MakanApp.Application.Organization;
using MakanApp.Domain.Assessment;
using MakanApp.Domain.Organization;

namespace MakanApp.Application.Assessment;

public sealed class ExamAttemptService(
    IAcademicContextResolver accessContextResolver,
    IExamAttemptStore store,
    IExamQuestionOrderRandomizer questionOrderRandomizer,
    TimeProvider timeProvider, IExamDeadlineFinalizer deadlines) : IExamAttemptService
{
    public async Task<StudentExamAttemptDto> StartAsync(
        Guid userId,
        Guid sessionId,
        Guid examId,
        StartExamCommand command,
        CancellationToken cancellationToken)
    {
        if (command.ClientOperationId == Guid.Empty)
        {
            throw Error(
                AssessmentErrorCodes.ExamStartIdempotencyConflict,
                "شناسه عملیات شروع آزمون الزامی است.");
        }

        var access = await GetStudentContextAsync(userId, sessionId, AcademicResourceKind.Exam, examId, cancellationToken);
        if (access.IsPersonal) await deadlines.FinalizeDueForExamAsync(examId, userId, cancellationToken);
        var organizationId = access.Scope;
        var nowUtc = UtcNow();
        await using var transaction = await store.BeginSerializableTransactionAsync(cancellationToken);
        access = await accessContextResolver.RevalidateAsync(access, cancellationToken);
        var context = await store.GetStartContextForUpdateAsync(
            organizationId,
            examId,
            userId,
            cancellationToken) ?? throw ExamNotFound();

        if (context.Participation is null)
        {
            throw AttemptNotAllowed();
        }

        var operationAttempt = await store.GetByClientOperationForUpdateAsync(
            organizationId,
            context.Participation.Id,
            command.ClientOperationId,
            cancellationToken);
        if (operationAttempt is not null && operationAttempt.ExamId != examId)
        {
            throw Error(
                AssessmentErrorCodes.ExamStartIdempotencyConflict,
                "شناسه عملیات برای درخواست شروع دیگری استفاده شده است.");
        }

        var attempts = await store.GetAttemptsForUpdateAsync(
            organizationId,
            examId,
            context.Participation.Id,
            cancellationToken);
        var idempotentAttempt = operationAttempt;
        if (idempotentAttempt is not null)
        {
            ExpireIfNeeded(idempotentAttempt, nowUtc);
            await store.SaveChangesAsync(cancellationToken);
            var existingRecord = await store.GetByIdAsync(
                organizationId,
                idempotentAttempt.Id,
                cancellationToken) ?? throw AttemptNotFound();
            await transaction.CommitAsync(cancellationToken);
            return ToDto(existingRecord, nowUtc);
        }

        var activeAttempt = attempts.SingleOrDefault(attempt => attempt.IsInProgress);
        if (activeAttempt is not null && activeAttempt.ContextKind == AcademicClassKind.OrganizationClass && activeAttempt.EffectiveDeadlineUtc <= nowUtc)
        {
            activeAttempt.MarkExpired(nowUtc);
            activeAttempt = null;
        }

        if (activeAttempt is not null)
        {
            var activeRecord = await store.GetByIdAsync(
                organizationId,
                activeAttempt.Id,
                cancellationToken) ?? throw AttemptNotFound();
            await transaction.CommitAsync(cancellationToken);
            return ToDto(activeRecord, nowUtc);
        }

        access.EnsureClassAllowsWrite();
        var version = context.Version;
        if (version is null ||
            !version.IsPublished ||
            context.Exam.Status != ExamStatus.Published)
        {
            throw Error(AssessmentErrorCodes.ExamNotPublished, "آزمون منتشرشده‌ای برای شروع وجود ندارد.");
        }

        var attemptNumber = attempts.Count + 1;
        ExamAttempt attempt;
        try
        {
            attempt = ExamAttempt.Start(
                organizationId,
                examId,
                version.Id,
                context.Exam.ClassId,
                context.Participation.Reference,
                command.ClientOperationId,
                attemptNumber,
                version.MaxAttempts,
                version.AvailableFromUtc,
                version.AvailableUntilUtc,
                version.DurationMinutes,
                nowUtc);
        }
        catch (ExamNotAvailableYetException)
        {
            throw Error(AssessmentErrorCodes.ExamNotAvailableYet, "بازه شروع آزمون هنوز آغاز نشده است.");
        }
        catch (ExamWindowClosedException)
        {
            throw Error(AssessmentErrorCodes.ExamWindowClosed, "بازه شروع آزمون پایان یافته است.");
        }
        catch (ExamAttemptsExhaustedException)
        {
            throw Error(AssessmentErrorCodes.ExamAttemptsExhausted, "تعداد تلاش‌های مجاز آزمون تمام شده است.");
        }

        if (context.Questions.Count == 0 || context.Questions.Any(
                question => question.Scope != organizationId ||
                            question.ExamVersionId != version.Id))
        {
            throw Error(
                AssessmentErrorCodes.ExamQuestionSetInvalid,
                "مجموعه سؤال‌های نسخه آزمون معتبر نیست.");
        }

        var orderedQuestions = version.RandomizationPolicy switch
        {
            ExamRandomizationPolicy.None => context.Questions.OrderBy(question => question.Order).ToArray(),
            ExamRandomizationPolicy.QuestionOrder => questionOrderRandomizer.Randomize(context.Questions),
            _ => throw Error(
                AssessmentErrorCodes.ExamQuestionSetInvalid,
                "سیاست ترتیب سؤال‌های آزمون معتبر نیست.")
        };
        var attemptQuestions = orderedQuestions
            .Select((question, index) => ExamAttemptQuestion.Create(attempt, question.Id, index + 1))
            .ToArray();

        store.Add(attempt);
        store.AddRange(attemptQuestions);
        await store.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(
            new ExamAttemptRecord(
                attempt,
                attemptQuestions.Select(attemptQuestion => new FrozenExamQuestionRecord(
                    attemptQuestion,
                    orderedQuestions.Single(question => question.Id == attemptQuestion.QuestionVersionId)))
                    .ToArray()),
            nowUtc);
    }

    public async Task<StudentExamAttemptDto> GetMyActiveAsync(
        Guid userId,
        Guid sessionId,
        Guid examId,
        CancellationToken cancellationToken)
    {
        var access = await GetStudentContextAsync(userId, sessionId, AcademicResourceKind.Exam, examId, cancellationToken);
        if (access.IsPersonal) await deadlines.FinalizeDueForExamAsync(examId, userId, cancellationToken);
        var nowUtc = UtcNow();
        var record = await store.GetOwnedActiveAsync(
            access.Scope,
            examId,
            userId,
            nowUtc,
            cancellationToken) ?? throw AttemptNotFound();
        return ToDto(record, nowUtc);
    }

    public async Task<StudentExamAttemptDto> GetAsync(
        Guid userId,
        Guid sessionId,
        Guid attemptId,
        CancellationToken cancellationToken)
    {
        var access = await GetStudentContextAsync(userId, sessionId, AcademicResourceKind.ExamAttempt, attemptId, cancellationToken);
        if (access.IsPersonal) await deadlines.FinalizeDueAttemptAsync(attemptId, cancellationToken);
        var nowUtc = UtcNow();
        var record = await store.GetOwnedByIdAsync(
            access.Scope,
            attemptId,
            userId,
            cancellationToken) ?? throw AttemptNotFound();
        return ToDto(record, nowUtc);
    }

    public async Task<IReadOnlyCollection<StudentExamAttemptSummaryDto>> GetMyAttemptsAsync(
        Guid userId,
        Guid sessionId,
        Guid examId,
        CancellationToken cancellationToken)
    {
        var access = await GetStudentContextAsync(userId, sessionId, AcademicResourceKind.Exam, examId, cancellationToken);
        if (access.IsPersonal) await deadlines.FinalizeDueForExamAsync(examId, userId, cancellationToken);
        var nowUtc = UtcNow();
        var records = await store.GetOwnedAttemptsAsync(
            access.Scope,
            examId,
            userId,
            cancellationToken);
        return records
            .OrderBy(record => record.Attempt.AttemptNumber)
            .Select(record => ToSummary(record.Attempt, nowUtc))
            .ToArray();
    }

    public async Task<AcademicPage<StudentExamAttemptSummaryDto>> GetMyAttemptsPageAsync(Guid userId, Guid sessionId,
        Guid examId, int page, int pageSize, CancellationToken ct)
    {
        PersonalAcademicReadService.Validate(new(page, pageSize));
        var access = await GetStudentContextAsync(userId, sessionId, AcademicResourceKind.Exam, examId, ct);
        if (access.IsPersonal) await deadlines.FinalizeDueForExamAsync(examId, userId, ct);
        var rows = await store.GetOwnedAttemptsPageAsync(access.Scope, examId, userId, page, pageSize, ct);
        var now = UtcNow();
        return new(rows.Items.Select(a => ToSummary(a, now)).ToArray(), page, pageSize, rows.Total);
    }

    private async Task<AcademicAccessContext> GetStudentContextAsync(
        Guid userId,
        Guid sessionId,
        AcademicResourceKind kind,
        Guid resourceId,
        CancellationToken cancellationToken)
    {
        var context = await accessContextResolver.ResolveAsync(userId, sessionId, kind, resourceId, AcademicOperation.Learn, false, cancellationToken);
        if (!context.IsLocalLearner && context.ActiveRole != OrganizationRole.Student)
        {
            throw AttemptNotAllowed();
        }

        return context;
    }

    private static void ExpireIfNeeded(ExamAttempt attempt, DateTime nowUtc)
    {
        if (attempt.ContextKind == AcademicClassKind.OrganizationClass && attempt.IsInProgress && attempt.EffectiveDeadlineUtc <= nowUtc)
        {
            attempt.MarkExpired(nowUtc);
        }
    }

    private static StudentExamAttemptDto ToDto(ExamAttemptRecord record, DateTime serverNowUtc) =>
        new(
            record.Attempt.Id,
            record.Attempt.ExamId,
            record.Attempt.ExamVersionId,
            record.Attempt.AttemptNumber,
            record.Attempt.StartedAtUtc,
            record.Attempt.EffectiveDeadlineUtc,
            serverNowUtc,
            EffectiveStatus(record.Attempt, serverNowUtc),
            record.Questions
                .OrderBy(item => item.AttemptQuestion.DisplayOrder)
                .Select(item => new StudentExamAttemptQuestionDto(
                    item.AttemptQuestion.Id,
                    item.Question.Id,
                    item.AttemptQuestion.DisplayOrder,
                    item.Question.Type,
                    item.Question.Prompt,
                    item.Question.Score,
                    item.Question.Options
                        .OrderBy(option => option.Order)
                        .Select(option => new StudentExamAttemptOptionDto(
                            option.Id,
                            option.Order,
                            option.Text))
                        .ToArray())
                { AttachmentPolicy = ExamQuestionAttachmentPolicyDto.From(item.Question) })
                .ToArray());

    private static StudentExamAttemptSummaryDto ToSummary(ExamAttempt attempt, DateTime serverNowUtc) =>
        new(
            attempt.Id,
            attempt.ExamVersionId,
            attempt.AttemptNumber,
            attempt.StartedAtUtc,
            attempt.EffectiveDeadlineUtc,
            serverNowUtc,
            EffectiveStatus(attempt, serverNowUtc));

    private static ExamAttemptStatus EffectiveStatus(ExamAttempt attempt, DateTime nowUtc) =>
        attempt.ContextKind == AcademicClassKind.OrganizationClass && attempt.IsInProgress && attempt.EffectiveDeadlineUtc <= nowUtc
            ? ExamAttemptStatus.Expired
            : attempt.Status;

    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;

    private static AssessmentException ExamNotFound() =>
        Error(AssessmentErrorCodes.ExamNotFound, "آزمون پیدا نشد.");

    private static AssessmentException AttemptNotFound() =>
        Error(AssessmentErrorCodes.ExamAttemptNotFound, "تلاش آزمون پیدا نشد.");

    private static AssessmentException AttemptNotAllowed() =>
        Error(AssessmentErrorCodes.ExamAttemptNotAllowed, "دسترسی به تلاش آزمون مجاز نیست.");

    private static AssessmentException Error(string code, string message) => new(code, message);
}
