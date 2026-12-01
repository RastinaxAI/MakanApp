using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Organization;
using MakanApp.Domain.Intelligence;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MakanApp.AiIntegrationProbe;

internal sealed partial class LiveAiScenario
{
    public async Task RunGenericContextAsync()
    {
        if (observation.UseServiceAuthentication) throw new InvalidOperationException("CONTEXT_PROBE_REQUIRES_CURRENT_AUTH_DISABLED_POLICY");
        _organizationId = await factory.CreateOrganizationAsync("Synthetic Context Acceptance");
        observation.OrganizationId = _organizationId; observation.ForeignOrganizationId = Guid.NewGuid();
        var classroom = await factory.CreateAcademicClassAsync(_organizationId); _classId = classroom.ClassId;
        const string classTitle = "CTX_ALPHA_831";
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<MakanDbContext>().Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [academic].[Classes] SET [Title]={classTitle} WHERE [Id]={_classId}");
        using var student = await CreateActorAsync(OrganizationRole.Student);
        using var parent = await CreateActorAsync(OrganizationRole.Parent);
        using var teacher = await CreateActorAsync(OrganizationRole.Teacher);
        using var manager = await CreateActorAsync(OrganizationRole.Manager);
        _studentId = await factory.CreateOrganizationPersonAsync(_organizationId, await factory.GetUserPersonIdAsync(student.UserId));
        await factory.CreateEnrollmentAsync(_organizationId, _classId, _studentId);
        await factory.CreateGuardianRelationAsync(parent.UserId, _organizationId, _studentId);
        await factory.CreateTeacherAssignmentAsync(_organizationId, _classId, teacher.MembershipId);
        var passed = 0;
        foreach (var actor in new[] { student, parent, teacher, manager, student })
        {
            var personal = passed == 8;
            // شناسه‌های fixture و payload فقط در حافظه هستند؛ خروجی صرفاً evidence امن دارد.
            var selection = new SelectAssistantContextCommand(personal ? AssistantDataContextKind.Personal : AssistantDataContextKind.OrganizationClass,
                Guid.NewGuid(), personal ? null : actor.MembershipId, personal ? null : actor.Role,
                actor.Role == OrganizationRole.Parent ? _studentId : null, personal ? null : _classId);
            using var oldResponse = await actor.Client.GetAsync("/api/v1/ai/assistant-context"); oldResponse.EnsureSuccessStatusCode();
            var old = oldResponse.StatusCode == System.Net.HttpStatusCode.NoContent ? null : await oldResponse.Content.ReadFromJsonAsync<AssistantContextResult>(jsonOptions);
            using var selected = await actor.Client.PutAsJsonAsync("/api/v1/ai/assistant-context", selection with { ExpectedVersion = old?.Version }, jsonOptions);
            selected.EnsureSuccessStatusCode();
            observation.ExpectedRole = personal ? "Personal" : actor.Role.ToString(); observation.ExpectedUserId = actor.UserId;
            observation.ExpectedStudentId = !personal && actor.Role is OrganizationRole.Student or OrganizationRole.Parent ? _studentId : null;
            observation.ExpectedClassId = personal ? null : _classId;
            foreach (var streaming in new[] { false, true })
            {
                var correlation = "context-live-" + Guid.NewGuid().ToString("N");
                var command = new SendAiChatCommand(personal ? "فقط حاصل ۲+۲ را به رقم بنویس." :
                    "فقط عنوان دقیق کلاس انتخاب‌شده را از context.subjects بنویس و هیچ متن اضافه ننویس.", null);
                using var request = new HttpRequestMessage(HttpMethod.Post, streaming ? "/api/v1/ai/chat/stream" : "/api/v1/ai/chat") {
                    Content = JsonContent.Create(command, options: jsonOptions) };
                request.Headers.Add("X-Correlation-ID", correlation); var start = Stopwatch.GetTimestamp();
                using var response = await actor.Client.SendAsync(request); string? error = null; var answer = new StringBuilder();
                var semantic = false; var complete = false;
                if (response.IsSuccessStatusCode)
                {
                    if (!streaming) { var result = (await response.Content.ReadFromJsonAsync<AiChatResult>(jsonOptions))!; answer.Append(result.Answer.Text); complete = true; }
                    else
                    {
                        using var reader = new StringReader(await response.Content.ReadAsStringAsync()); string? line; string? eventName = null;
                        while ((line = reader.ReadLine()) is not null)
                        {
                            if (line.StartsWith("event: ")) eventName = line[7..];
                            if (!line.StartsWith("data: ")) continue;
                            using var item = JsonDocument.Parse(line[6..]);
                            if (eventName == "start") observation.ModelAlias = item.RootElement.GetProperty("modelAlias").GetString() == "education-fast" ? "education-fast" : "other";
                            if (eventName == "delta") answer.Append(item.RootElement.GetProperty("text").GetString());
                            if (eventName == "done") complete = true;
                            if (eventName == "error") error = "STREAM_ERROR";
                        }
                    }
                    semantic = personal ? answer.ToString().Contains('4') || answer.ToString().Contains('۴') : answer.ToString().Contains(classTitle, StringComparison.Ordinal);
                }
                else
                {
                    using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                    var code = problem.RootElement.TryGetProperty("code", out var value) ? value.GetString() : null;
                    error = code is AiServiceErrorCodes.ServiceTimeout or AiServiceErrorCodes.ServiceUnavailable or AiServiceErrorCodes.ContextNotAllowed or
                        AiServiceErrorCodes.ResponseInvalid or AiServiceErrorCodes.InvalidRequest or AiServiceErrorCodes.RateLimited ? code : "OTHER_SAFE_FAILURE";
                }
                var valid = complete && semantic && error is null && observation.PayloadsSafe && observation.AiHttpStatus == 200;
                LiveAiProgram.EvidenceOutput.WriteLine(JsonSerializer.Serialize(new { stage = "generic_context_live", role = observation.ExpectedRole,
                    streaming, passed = valid, semanticMatch = semantic, completed = complete, backendStatus = (int)response.StatusCode,
                    backendError = error, aiStatus = observation.AiHttpStatus, aiError = observation.AiErrorCode,
                    requestId = observation.RequestId, correlationId = observation.CorrelationId,
                    elapsedMs = Math.Round(Stopwatch.GetElapsedTime(start).TotalMilliseconds, 1), modelAlias = observation.ModelAlias }));
                if (valid) passed++;
                // در شکست upstream، همان درخواست تکرار نمی‌شود و loop بازیابی نداریم.
                if (!valid) throw new InvalidOperationException("LIVE_CONTEXT_NOT_ACCEPTED");
            }
        }
        Require(passed == 10 && observation.MetricsSafe, "generic_context_all_roles_nonstream_stream");
        await DirectGenericContextAsync(student, classTitle);
    }
    private async Task DirectGenericContextAsync(Actor student, string classTitle)
    {
        var previous = (await student.Client.GetFromJsonAsync<AssistantContextResult>("/api/v1/ai/assistant-context", jsonOptions))!;
        using var selected = await student.Client.PutAsJsonAsync("/api/v1/ai/assistant-context", new SelectAssistantContextCommand(
            AssistantDataContextKind.OrganizationClass, Guid.NewGuid(), student.MembershipId, OrganizationRole.Student,
            ClassId: _classId, ExpectedVersion: previous.Version), jsonOptions);
        selected.EnsureSuccessStatusCode();
        await using var scope = application.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var session = await db.UserSessions.Where(x => x.UserId == student.UserId && x.RevokedAtUtc == null).Select(x => x.Id).SingleAsync();
        var context = await scope.ServiceProvider.GetRequiredService<AssistantContextResolver>().ResolveAsync(student.UserId, session, default);
        var data = await scope.ServiceProvider.GetRequiredService<IAiGenericChatContextBuilder>().BuildAsync(context, _studentId, default);
        observation.ExpectedRole = "Student"; observation.ExpectedUserId = student.UserId;
        observation.ExpectedClassId = _classId; observation.ExpectedStudentId = _studentId;
        var request = new AiChatRequest(Guid.NewGuid().ToString("N"), "direct-context-" + Guid.NewGuid().ToString("N"), null,
            new(student.UserId.ToString("D"), "Student"), new(_organizationId.ToString("D"), _organizationId.ToString("D"), _classId.ToString("D"), _studentId.ToString("D")),
            new("فقط عنوان دقیق کلاس انتخاب‌شده را از context.subjects بنویس."), data);
        var start = Stopwatch.GetTimestamp();
        var result = await scope.ServiceProvider.GetRequiredService<IAiServiceClient>().ChatAsync(request, default);
        var semantic = result.Answer.Text.Contains(classTitle, StringComparison.Ordinal);
        LiveAiProgram.EvidenceOutput.WriteLine(JsonSerializer.Serialize(new { stage = "generic_context_direct_ai", passed = semantic && observation.PayloadsSafe,
            semanticMatch = semantic, aiStatus = observation.AiHttpStatus, aiError = observation.AiErrorCode, requestId = observation.RequestId,
            correlationId = observation.CorrelationId, elapsedMs = Math.Round(Stopwatch.GetElapsedTime(start).TotalMilliseconds, 1), modelAlias = observation.ModelAlias }));
        Require(semantic && observation.PayloadsSafe && observation.MetricsSafe, "generic_context_direct_contract_accepted");
    }

}
