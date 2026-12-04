using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using MakanApp.Application.Messaging;
using MakanApp.Domain.Messaging;
using MakanApp.Domain.Organization;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task GlobalDirectUsesPersonalAssetFromSelectedOrganizationAndStillRequiresActualMediaApproval()
    {
        using var setup = await CreateMediaReviewSetupAsync();
        var firstOrg = await SelectGlobalRoleFixtureAsync(setup.SenderClient, setup.Sender.UserId, "Manager");
        var secondOrg = await SelectGlobalRoleFixtureAsync(setup.RecipientClient, setup.Recipient.UserId, "Student");
        Assert.NotEqual(firstOrg, secondOrg);
        var direct = await StartDirectAndReadAsync(setup.SenderClient, setup.Recipient.UserId, ConversationScope.Organization);
        Assert.Equal(ConversationScope.Personal, direct.Scope); Assert.Equal(setup.ConversationId, direct.ConversationId);
        var file = await UploadMediaReviewFileAsync(setup.SenderClient, "application/pdf", "فایل شخصی در بافت سازمانی.pdf", WorkspaceType.Personal);
        Assert.Null(file.OrganizationId);
        var command = MediaCommand(file);
        using (var pending = await setup.SenderClient.PostAsJsonAsync($"/api/v1/conversations/{direct.ConversationId}/messages", command, JsonOptions))
            await AssertMediaPendingAsync(pending);
        using (var hidden = await setup.RecipientClient.GetAsync($"/api/v1/files/{file.Id}/content")) Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        var status = await MediaStatusAsync(setup.SenderClient, file.Id);
        Assert.Equal(MediaReviewState.PendingReview, status.State); Assert.False(status.AttachmentAllowed);
        await DecideMediaAsync(setup.ModeratorClient, status.ReviewReference!.Value, ModerationActionType.MediaApproved);
        MessageReceiptResult sent;
        using (var approved = await setup.SenderClient.PostAsJsonAsync($"/api/v1/conversations/{direct.ConversationId}/messages", command, JsonOptions))
        { approved.EnsureSuccessStatusCode(); sent = (await approved.Content.ReadFromJsonAsync<MessageReceiptResult>(JsonOptions))!; }
        using (var retry = await setup.SenderClient.PostAsJsonAsync($"/api/v1/conversations/{direct.ConversationId}/messages", command, JsonOptions))
        { retry.EnsureSuccessStatusCode(); Assert.Equal(sent.MessageId, (await retry.Content.ReadFromJsonAsync<MessageReceiptResult>(JsonOptions))!.MessageId); }
        using (var download = await setup.RecipientClient.GetAsync($"/api/v1/files/{file.Id}/content"))
        {
            download.EnsureSuccessStatusCode();
            Assert.Equal(file.Sha256Hash, Convert.ToHexString(SHA256.HashData(await download.Content.ReadAsByteArrayAsync())), ignoreCase: true);
        }
        var organizationFile = await UploadMediaReviewFileAsync(setup.SenderClient, "application/pdf", "فایل محدود سازمان.pdf", WorkspaceType.Organization);
        Assert.Equal(firstOrg, organizationFile.OrganizationId);
        using var denied = await setup.SenderClient.PostAsJsonAsync($"/api/v1/conversations/{direct.ConversationId}/messages", MediaCommand(organizationFile), JsonOptions);
        Assert.False(denied.IsSuccessStatusCode);
        Assert.Equal(MessagingErrorCodes.MessageAttachmentNotAllowed, await ReadProblemCodeAsync(denied));
        using var inaccessible = await setup.RecipientClient.GetAsync($"/api/v1/files/{organizationFile.Id}/content");
        Assert.Equal(HttpStatusCode.NotFound, inaccessible.StatusCode);
        Assert.Single(await factory.GetMessagesAsync(direct.ConversationId));
    }
}
