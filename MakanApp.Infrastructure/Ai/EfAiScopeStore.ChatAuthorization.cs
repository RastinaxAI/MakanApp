using System.Text.Json;
using MakanApp.Application.Organization;
using MakanApp.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Ai;

public sealed partial class EfAiScopeStore
{
    // فقط در transaction کوتاه History اجرا می‌شود؛ قفل خواندن تا commit نگه داشته می‌شود و هیچ HTTP در آن نیست.
    private async Task HoldChatAuthorizationAsync(AccessContext context, Guid? learner, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var org = context.OrganizationId!.Value;
        var member = context.MembershipId!.Value;
        var classes = JsonSerializer.Serialize(ids.Order());
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT [Id] FROM [organization].[Organizations] WITH (HOLDLOCK) WHERE [Id]={org};
            SELECT [Id] FROM [organization].[Memberships] WITH (HOLDLOCK) WHERE [Id]={member} AND [OrganizationId]={org};
            SELECT [Id] FROM [organization].[RoleAssignments] WITH (HOLDLOCK) WHERE [MembershipId]={member};
            SELECT [Id] FROM [identity].[UserSessions] WITH (HOLDLOCK) WHERE [Id]={context.SessionId} AND [UserId]={context.UserId};
            SELECT [SessionId] FROM [intelligence].[AssistantContextSelections] WITH (HOLDLOCK) WHERE [SessionId]={context.SessionId} AND [UserId]={context.UserId};
            SELECT [Id] FROM [academic].[Classes] WITH (HOLDLOCK) WHERE [OrganizationId]={org}
                AND [Id] IN (SELECT [value] FROM OPENJSON({classes}) WITH ([value] uniqueidentifier '$'));
            """, ct);
        if (context.ActiveRole == OrganizationRole.Teacher)
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                SELECT [Id] FROM [academic].[TeacherAssignments] WITH (HOLDLOCK)
                WHERE [OrganizationId]={org} AND [TeacherMembershipId]={member}
                  AND [ClassId] IN (SELECT [value] FROM OPENJSON({classes}) WITH ([value] uniqueidentifier '$'));
                """, ct);
        if (context.ActiveRole is OrganizationRole.Student or OrganizationRole.Parent)
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                SELECT [Id] FROM [organization].[OrganizationPersons] WITH (HOLDLOCK) WHERE [OrganizationId]={org} AND [Id]={learner};
                SELECT [Id] FROM [academic].[Enrollments] WITH (HOLDLOCK) WHERE [OrganizationId]={org}
                  AND [LearnerOrganizationPersonId]={learner}
                  AND [ClassId] IN (SELECT [value] FROM OPENJSON({classes}) WITH ([value] uniqueidentifier '$'));
                """, ct);
            if (context.ActiveRole == OrganizationRole.Parent)
                await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                    SELECT [Id] FROM [guardian].[GuardianRelations] WITH (HOLDLOCK) WHERE [OrganizationId]={org}
                      AND [GuardianUserId]={context.UserId} AND [LearnerOrganizationPersonId]={learner};
                    """, ct);
        }
    }
}
