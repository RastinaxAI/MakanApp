using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Academic;
using MakanApp.Application.Assessment;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Assessment;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class AssignmentEndpointsTests
{
    [Fact]
    public async Task AcademyAssignmentWindowAndResultPublicationGateClassClosure()
    {
        var now = DateTime.UtcNow;
        _factory.Clock.SetUtcNow(now);
        try
        {
            using var manager = _factory.CreateClient();
            using var student = _factory.CreateClient();
            var actor = await CreateManagerAsync(manager);
            var teacherClass = await _factory.CreateAcademicClassAsync(actor.OrganizationId);
            var classId = teacherClass.ClassId;
            await CreateStudentAsync(student, actor.OrganizationId, classId);
            using var post = await manager.PostAsJsonAsync($"/api/v1/academic/classes/{classId}/assignments",
                NewDraftCommand(dueAtUtc: now.AddMinutes(2)), JsonOptions);
            post.EnsureSuccessStatusCode();
            var draft = await ReadRequiredAsync<AssignmentResult>(post);
            await PublishAsync(manager, draft);
            var attempt = await SaveSubmissionDraftAsync(student, await CreateSubmissionDraftAsync(student, draft.Id), "تمرین نهایی");
            var receipt = await SubmitAsync(student, attempt);
            var classroom = Assert.Single((await manager.GetFromJsonAsync<ClassResult[]>($"/api/v1/academic/classes?classId={classId}", JsonOptions))!);
            var path = $"/api/v1/academic/classes/{classId}";
            using var open = await manager.PostAsJsonAsync(path + "/complete",
                new AcademicLifecycleCommand(classroom.Version, "پایان"), JsonOptions);
            Assert.Equal(HttpStatusCode.Conflict, open.StatusCode);
            Assert.Equal(AcademicLifecycleErrorCodes.ClassHasOpenAssignments, await ReadProblemCodeAsync(open));

            _factory.Clock.SetUtcNow(now.AddMinutes(3));
            using var complete = await manager.PostAsJsonAsync(path + "/complete",
                new AcademicLifecycleCommand(classroom.Version, "پایان"), JsonOptions);
            complete.EnsureSuccessStatusCode();
            var completed = await ReadRequiredAsync<ClassResult>(complete);
            Assert.Equal(ClassStatus.Completed, completed.Status);
            using var archiveBeforeGrade = await manager.PostAsJsonAsync(path + "/archive",
                new AcademicLifecycleCommand(completed.Version, "بایگانی"), JsonOptions);
            Assert.Equal(HttpStatusCode.Conflict, archiveBeforeGrade.StatusCode);
            Assert.Equal(AcademicLifecycleErrorCodes.ClassHasUnreleasedGrades, await ReadProblemCodeAsync(archiveBeforeGrade));
            using var invalidNewDraft = await manager.PostAsJsonAsync(path + "/assignments",
                NewDraftCommand(dueAtUtc: now.AddDays(1)), JsonOptions);
            Assert.Equal(HttpStatusCode.Conflict, invalidNewDraft.StatusCode);
            Assert.Equal(AcademicErrorCodes.ClassNotActive, await ReadProblemCodeAsync(invalidNewDraft));
            var grade = await SaveEvaluationAsync(manager, attempt.Id, 17.25m);
            using var archiveBeforeRelease = await manager.PostAsJsonAsync(path + "/archive",
                new AcademicLifecycleCommand(completed.Version, "بایگانی"), JsonOptions);
            Assert.Equal(AcademicLifecycleErrorCodes.ClassHasUnreleasedGrades, await ReadProblemCodeAsync(archiveBeforeRelease));
            var release = await ReleaseEvaluationAsync(manager, attempt.Id, grade.RowVersion);
            using var archive = await manager.PostAsJsonAsync(path + "/archive",
                new AcademicLifecycleCommand(completed.Version, "بایگانی"), JsonOptions);
            archive.EnsureSuccessStatusCode();
            Assert.Equal(ClassStatus.Archived, (await ReadRequiredAsync<ClassResult>(archive)).Status);
            using var result = await student.GetAsync($"/api/v1/academic/submission-attempts/{attempt.Id}/result");
            result.EnsureSuccessStatusCode();
            Assert.Equal(17.25m, (await ReadRequiredAsync<StudentReleasedResult>(result)).Score);
            Assert.Equal(receipt, await SubmitAsync(student, attempt));
            Assert.Equal(release, await ReleaseEvaluationAsync(manager, attempt.Id, grade.RowVersion));
            using var closedGrade = await manager.PutAsJsonAsync($"/api/v1/academic/submission-attempts/{attempt.Id}/evaluation",
                new SaveEvaluationDraftCommand(0, null, null, null, null), JsonOptions);
            Assert.Equal(HttpStatusCode.Conflict, closedGrade.StatusCode);
            Assert.Equal(AcademicErrorCodes.ClassNotActive, await ReadProblemCodeAsync(closedGrade));
        }
        finally { _factory.Clock.UseSystemTime(); }
    }
}

public sealed partial class ExamEndpointsTests
{
    [Fact]
    public async Task AcademyClassFenceRejectsPublishedExamWindowAndActiveAttemptWithoutChangingThem()
    {
        var now = DateTime.UtcNow;
        var closesAt = now.AddMinutes(2);
        _factory.Clock.SetUtcNow(now);
        try
        {
            using var manager = _factory.CreateClient();
            using var learner = _factory.CreateClient();
            var setup = await CreateAttemptExamAsync(manager, availableFromUtc: now.AddMinutes(-1), availableUntilUtc: closesAt);
            await CreateStudentAsync(learner, setup.Manager.OrganizationId, setup.ClassId);
            var classroom = Assert.Single((await manager.GetFromJsonAsync<ClassResult[]>($"/api/v1/academic/classes?classId={setup.ClassId}", JsonOptions))!);
            var path = $"/api/v1/academic/classes/{setup.ClassId}";
            var command = new AcademicLifecycleCommand(classroom.Version, "پایان");
            using var window = await manager.PostAsJsonAsync(path + "/complete", command, JsonOptions);
            Assert.Equal(HttpStatusCode.Conflict, window.StatusCode);
            Assert.Equal(AcademicLifecycleErrorCodes.ClassHasOpenExams, await ReadProblemCodeAsync(window));
            var active = await StartAttemptAsync(learner, setup.Exam.Id);
            using var attempt = await manager.PostAsJsonAsync(path + "/complete", command, JsonOptions);
            Assert.Equal(HttpStatusCode.Conflict, attempt.StatusCode);
            Assert.Equal(AcademicLifecycleErrorCodes.ClassHasExamAttempts, await ReadProblemCodeAsync(attempt));
            Assert.Equal(ExamAttemptStatus.InProgress, active.Status);
            Assert.Equal(1, await _factory.CountExamAttemptsAsync(setup.Exam.Id));
            Assert.Equal(classroom.Version,
                Assert.Single((await manager.GetFromJsonAsync<ClassResult[]>($"/api/v1/academic/classes?classId={setup.ClassId}", JsonOptions))!).Version);

            var lease = await AcquireLeaseAsync(learner, active.ExamAttemptId);
            var finalize = new FinalizeExamCommand(Guid.NewGuid(), 0, lease.WriteLeaseVersion);
            var finalReceipt = await FinalizeAsync(learner, active.ExamAttemptId, finalize);
            _factory.Clock.SetUtcNow(closesAt.AddSeconds(1));
            using var complete = await manager.PostAsJsonAsync(path + "/complete", command, JsonOptions);
            complete.EnsureSuccessStatusCode();
            var completed = await ReadRequiredAsync<ClassResult>(complete);
            Assert.Equal(ClassStatus.Completed, completed.Status);
            var archiveCommand = new AcademicLifecycleCommand(completed.Version, "بایگانی");
            using var beforeRelease = await manager.PostAsJsonAsync(path + "/archive", archiveCommand, JsonOptions);
            Assert.Equal(HttpStatusCode.Conflict, beforeRelease.StatusCode);
            Assert.Equal(AcademicLifecycleErrorCodes.ClassHasUnreleasedGrades, await ReadProblemCodeAsync(beforeRelease));
            var grade = await InitializeGradeAsync(manager, active.ExamAttemptId);
            grade = await CompleteGradeAsync(manager, active.ExamAttemptId,
                new CompleteExamGradeCommand(null, null, null, grade.RowVersion));
            var release = new ReleaseExamGradeCommand(Guid.NewGuid(), grade.RowVersion);
            var published = await ReleaseGradeAsync(manager, active.ExamAttemptId, release);
            using var archive = await manager.PostAsJsonAsync(path + "/archive", archiveCommand, JsonOptions);
            archive.EnsureSuccessStatusCode();
            Assert.Equal(ClassStatus.Archived, (await ReadRequiredAsync<ClassResult>(archive)).Status);
            Assert.Equal(finalReceipt, await FinalizeAsync(learner, active.ExamAttemptId, finalize));
            Assert.Equal(published, await ReleaseGradeAsync(manager, active.ExamAttemptId, release));
        }
        finally { _factory.Clock.UseSystemTime(); }
    }
}
