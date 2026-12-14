using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Academic;
using MakanApp.Application.Messaging;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Messaging;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task AcademyClosureKeepsOfficialIdentityAndHistoryAndDoesNotFenceGlobalDirect()
    {
        using var s = await CreateOfficialScenarioAsync();
        var spaces = (await s.Manager.GetFromJsonAsync<OfficialSpacesPairResult>($"/api/v1/organization/classes/{s.ClassId}/official-spaces", JsonOptions))!;
        var group = spaces.Group.ConversationId!.Value;
        var channel = spaces.Channel.ConversationId!.Value;
        var route = "/api/v1/conversations/direct";
        var intent = new StartDirectConversationCommand(s.StudentId, ConversationScope.Organization);
        using var first = await s.Manager.PostAsJsonAsync(route, intent, JsonOptions);
        first.EnsureSuccessStatusCode();
        var direct = (await first.Content.ReadFromJsonAsync<DirectConversationResult>(JsonOptions))!;
        var messageRoute = $"/api/v1/conversations/{group}/messages";
        using var before = await s.Manager.PostAsJsonAsync(messageRoute, new SendMessageCommand
            { ClientMessageId = Guid.NewGuid(), Text = "سابقهٔ کلاس" }, JsonOptions);
        before.EnsureSuccessStatusCode();
        var message = (await before.Content.ReadFromJsonAsync<MessageReceiptResult>(JsonOptions))!;
        var c = Assert.Single((await s.Manager.GetFromJsonAsync<ClassResult[]>($"/api/v1/academic/classes?classId={s.ClassId}", JsonOptions))!);
        var classPath = $"/api/v1/academic/classes/{s.ClassId}";
        using var complete = await s.Manager.PostAsJsonAsync(classPath + "/complete", new AcademicLifecycleCommand(c.Version, "پایان"), JsonOptions);
        complete.EnsureSuccessStatusCode();
        var stopped = (await complete.Content.ReadFromJsonAsync<ClassResult>(JsonOptions))!;
        Assert.Equal(ClassStatus.Completed, stopped.Status);
        using var archive = await s.Manager.PostAsJsonAsync(classPath + "/archive", new AcademicLifecycleCommand(stopped.Version, "بایگانی"), JsonOptions);
        archive.EnsureSuccessStatusCode();
        using var denied = await s.Student.PostAsJsonAsync(messageRoute, new SendMessageCommand
            { ClientMessageId = Guid.NewGuid(), Text = "ارسال پس از بایگانی" }, JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var ownDirect = await s.Manager.PostAsJsonAsync(route, intent, JsonOptions);
        ownDirect.EnsureSuccessStatusCode();
        Assert.Equal(direct.ConversationId, (await ownDirect.Content.ReadFromJsonAsync<DirectConversationResult>(JsonOptions))!.ConversationId);
        using var delivered = await s.Manager.PostAsJsonAsync($"/api/v1/conversations/{direct.ConversationId}/messages", new SendMessageCommand
            { ClientMessageId = Guid.NewGuid(), Text = "گفتگوی مستقل" }, JsonOptions);
        delivered.EnsureSuccessStatusCode();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        Assert.Equal(new[] { group, channel }.Order(), (await db.Conversations.Where(x => x.AcademicClassId == s.ClassId)
            .Select(cn => cn.Id).ToArrayAsync()).Order());
        Assert.True(await db.Messages.AnyAsync(m => m.Id == message.MessageId && m.ConversationId == group));
        Assert.Equal(EnrollmentStatus.Active, await factory.GetEnrollmentStatusAsync(s.EnrollmentId));
    }
}
