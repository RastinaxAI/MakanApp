using MakanApp.Api.Authentication;
using MakanApp.Application.Ai;
using Microsoft.AspNetCore.Mvc;

namespace MakanApp.Api.Controllers;

public sealed partial class AiController
{
    [HttpPost("conversations/search")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<AiHistoryList>> Search(SearchAiHistoryCommand command, CancellationToken ct) =>
        Ok(await chatService.SearchAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), command, ct));

    [HttpPut("conversations/{conversationId:guid}/title")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Rename(Guid conversationId, RenameAiConversationCommand command, CancellationToken ct) =>
        Change(conversationId, new RenameHistory(command.Title), ct);

    [HttpDelete("conversations/{conversationId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Delete(Guid conversationId, CancellationToken ct) =>
        Change(conversationId, new DeleteHistory(), ct);

    [HttpPut("conversations/{conversationId:guid}/responses/{responseId:guid}/feedback")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Feedback(Guid conversationId, Guid responseId, [FromBody] SetAiFeedbackCommand command, CancellationToken ct) =>
        Change(conversationId, new ChangeHistoryFeedback(responseId, command), ct);

    [HttpDelete("conversations/{conversationId:guid}/responses/{responseId:guid}/feedback")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> RemoveFeedback(Guid conversationId, Guid responseId, CancellationToken ct) =>
        Change(conversationId, new ChangeHistoryFeedback(responseId, null), ct);

    private async Task<IActionResult> Change(Guid id, AiHistoryChange change, CancellationToken ct)
    {
        await chatService.ChangeAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), id, change, ct);
        return NoContent();
    }
}
