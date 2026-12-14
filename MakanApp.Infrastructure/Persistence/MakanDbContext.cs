using MakanApp.Domain.Academic;
using MakanApp.Domain.Assessment;
using MakanApp.Domain.Commerce;
using MakanApp.Domain.Guardian;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Messaging;
using MakanApp.Domain.Notification;
using MakanApp.Domain.Organization;
using MakanApp.Domain.Platform;
using MakanApp.Domain.Reports;
using MakanApp.Domain.Storage;
using MakanApp.Infrastructure.Messaging;
using MakanApp.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Persistence;

public sealed class MakanDbContext(DbContextOptions<MakanDbContext> options, TimeProvider? timeProvider = null,
    MakanApp.Application.Commerce.CommercialOptions? commercialOptions = null)
    : DbContext(options)
{
    public DbSet<MakanApp.Domain.Intelligence.AiConversation> AiConversations => Set<MakanApp.Domain.Intelligence.AiConversation>();
    public DbSet<MakanApp.Domain.Intelligence.AiConversationTurn> AiConversationTurns => Set<MakanApp.Domain.Intelligence.AiConversationTurn>();
    public DbSet<SchoolApplication> SchoolApplications => Set<SchoolApplication>();
    public DbSet<SchoolApplicationHistory> SchoolApplicationHistories => Set<SchoolApplicationHistory>();
    public DbSet<SchoolEstablishmentOffering> SchoolEstablishmentOfferings => Set<SchoolEstablishmentOffering>();
    public DbSet<SchoolOfferingOperation> SchoolOfferingOperations => Set<SchoolOfferingOperation>();
    public DbSet<SchoolApplicationRevision> SchoolApplicationRevisions => Set<SchoolApplicationRevision>();
    public DbSet<SchoolApplicationDocument> SchoolApplicationDocuments => Set<SchoolApplicationDocument>();
    public DbSet<SchoolApplicationDecision> SchoolApplicationDecisions => Set<SchoolApplicationDecision>();
    public DbSet<SchoolApplicationOperation> SchoolApplicationOperations => Set<SchoolApplicationOperation>();
    public DbSet<MakanApp.Domain.Intelligence.AssistantContextSelection> AssistantContextSelections => Set<MakanApp.Domain.Intelligence.AssistantContextSelection>();
    public DbSet<AccountDeletionRequest> AccountDeletionRequests => Set<AccountDeletionRequest>();
    public DbSet<AccountDeletionStep> AccountDeletionSteps => Set<AccountDeletionStep>();
    public DbSet<MakanApp.Domain.Knowledge.AccountDeletionKnowledgePurge> AccountDeletionKnowledgePurges => Set<MakanApp.Domain.Knowledge.AccountDeletionKnowledgePurge>();
    public DbSet<PhoneChangeRequest> PhoneChangeRequests => Set<PhoneChangeRequest>();
    public DbSet<MakanApp.Domain.Support.SupportTicket> SupportTickets => Set<MakanApp.Domain.Support.SupportTicket>();
    public DbSet<MakanApp.Domain.Support.SupportTicketMessage> SupportTicketMessages => Set<MakanApp.Domain.Support.SupportTicketMessage>();
    public DbSet<MakanApp.Domain.Support.SupportTicketAttachment> SupportTicketAttachments => Set<MakanApp.Domain.Support.SupportTicketAttachment>();
    public DbSet<MakanApp.Domain.Support.SupportTicketOperation> SupportTicketOperations => Set<MakanApp.Domain.Support.SupportTicketOperation>();
    public DbSet<AddressBookEntry> AddressBookEntries => Set<AddressBookEntry>();
    public DbSet<ContactPhone> ContactPhones => Set<ContactPhone>();
    public DbSet<ContactSyncDevice> ContactSyncDevices => Set<ContactSyncDevice>();
    public DbSet<ContactDeviceBinding> ContactDeviceBindings => Set<ContactDeviceBinding>();
    public DbSet<ContactSyncState> ContactSyncStates => Set<ContactSyncState>();
    public DbSet<ContactSyncOperation> ContactSyncOperations => Set<ContactSyncOperation>();
    public DbSet<AcademicPeriod> AcademicPeriods => Set<AcademicPeriod>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<ClassLesson> ClassLessons => Set<ClassLesson>();
    public DbSet<ClassLessonAttachment> ClassLessonAttachments => Set<ClassLessonAttachment>();
    public DbSet<MakanApp.Domain.Academic.Class> Classes => Set<MakanApp.Domain.Academic.Class>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<TeacherAssignment> TeacherAssignments => Set<TeacherAssignment>();
    public DbSet<Session> AcademicSessions => Set<Session>();
    public DbSet<ScheduleRule> ScheduleRules => Set<ScheduleRule>();
    public DbSet<Attendance> Attendance => Set<Attendance>();
    public DbSet<AttendanceRevision> AttendanceRevisions => Set<AttendanceRevision>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<AssignmentVersion> AssignmentVersions => Set<AssignmentVersion>();
    public DbSet<AssignmentRecipient> AssignmentRecipients => Set<AssignmentRecipient>();
    public DbSet<SubmissionAttempt> SubmissionAttempts => Set<SubmissionAttempt>();
    public DbSet<SubmissionAttachment> SubmissionAttachments => Set<SubmissionAttachment>();
    public DbSet<EvaluationRevision> EvaluationRevisions => Set<EvaluationRevision>();
    public DbSet<GradeRelease> GradeReleases => Set<GradeRelease>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<ExamVersion> ExamVersions => Set<ExamVersion>();
    public DbSet<QuestionVersion> QuestionVersions => Set<QuestionVersion>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<AssignmentVersionAttachment> AssignmentVersionAttachments => Set<AssignmentVersionAttachment>();
    public DbSet<ExamAttemptQuestion> ExamAttemptQuestions => Set<ExamAttemptQuestion>();
    public DbSet<AnswerRevision> AnswerRevisions => Set<AnswerRevision>();
    public DbSet<AnswerRevisionAttachment> AnswerRevisionAttachments => Set<AnswerRevisionAttachment>();
    public DbSet<ExamFinalAnswer> ExamFinalAnswers => Set<ExamFinalAnswer>();
    public DbSet<ExamGradeRevision> ExamGradeRevisions => Set<ExamGradeRevision>();
    public DbSet<ExamQuestionGrade> ExamQuestionGrades => Set<ExamQuestionGrade>();
    public DbSet<ExamGradeRelease> ExamGradeReleases => Set<ExamGradeRelease>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<PersonalClassRequestRevision> PersonalClassRequestRevisions => Set<PersonalClassRequestRevision>();
    public DbSet<PersonalClassRequestRevisionEvent> PersonalClassRequestRevisionEvents => Set<PersonalClassRequestRevisionEvent>();
    public DbSet<PersonalClassRequest> PersonalClassRequests => Set<PersonalClassRequest>();
    public DbSet<PersonalClassJoinRequest> PersonalClassJoinRequests => Set<PersonalClassJoinRequest>();
    public DbSet<PersonalClassManagerTransfer> PersonalClassManagerTransfers => Set<PersonalClassManagerTransfer>();
    public DbSet<PersonalClass> PersonalClasses => Set<PersonalClass>();
    public DbSet<PersonalClassInvitation> PersonalClassInvitations => Set<PersonalClassInvitation>();
    public DbSet<PersonalClassParticipant> PersonalClassParticipants => Set<PersonalClassParticipant>();
    public DbSet<PersonalClassAcademicGrant> PersonalClassAcademicGrants => Set<PersonalClassAcademicGrant>();
    public DbSet<UsageReservation> UsageReservations => Set<UsageReservation>();
    public DbSet<SubscriptionAmendment> SubscriptionAmendments => Set<SubscriptionAmendment>();
    public DbSet<PlanVersion> PlanVersions => Set<PlanVersion>();
    public DbSet<PlanEntitlement> PlanEntitlements => Set<PlanEntitlement>();
    public DbSet<PlanQuotaDefinition> PlanQuotaDefinitions => Set<PlanQuotaDefinition>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<UsageLedgerEntry> UsageLedgerEntries => Set<UsageLedgerEntry>();
    public DbSet<PlanVersionPrice> PlanVersionPrices => Set<PlanVersionPrice>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<PaymentAttempt> PaymentAttempts => Set<PaymentAttempt>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentAttemptEvent> PaymentAttemptEvents => Set<PaymentAttemptEvent>();
    public DbSet<User> Users => Set<User>();
    public DbSet<CommunicationAgeVerification> CommunicationAgeVerifications => Set<CommunicationAgeVerification>();
    public DbSet<Person> Persons => Set<Person>();
    public DbSet<UserCredential> UserCredentials => Set<UserCredential>();
    public DbSet<OtpDispatchReservation> OtpDispatchReservations => Set<OtpDispatchReservation>();
    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<OfficialSpaceProvision> OfficialSpaceProvisions => Set<OfficialSpaceProvision>();
    public DbSet<AcademicActivityPublication> AcademicActivityPublications => Set<AcademicActivityPublication>();
    public DbSet<AcademicActivityDelivery> AcademicActivityDeliveries => Set<AcademicActivityDelivery>();
    public DbSet<ConversationInvitation> ConversationInvitations => Set<ConversationInvitation>();
    public DbSet<ConversationInitialTarget> ConversationInitialTargets => Set<ConversationInitialTarget>();
    public DbSet<ConversationParticipant> ConversationParticipants => Set<ConversationParticipant>();
    public DbSet<ConversationUserState> ConversationUserStates => Set<ConversationUserState>();
    public DbSet<ChatFolder> ChatFolders => Set<ChatFolder>();
    public DbSet<FolderConversationOverride> FolderConversationOverrides => Set<FolderConversationOverride>();
    public DbSet<SavedMessageOrganization> SavedMessageOrganizations => Set<SavedMessageOrganization>();
    public DbSet<SavedMessageLabel> SavedMessageLabels => Set<SavedMessageLabel>();
    public DbSet<ConversationInviteLink> ConversationInviteLinks => Set<ConversationInviteLink>();
    public DbSet<ConversationJoinRequest> ConversationJoinRequests => Set<ConversationJoinRequest>();
    public DbSet<ConversationMemberRestriction> ConversationMemberRestrictions => Set<ConversationMemberRestriction>();
    public DbSet<ConversationTopic> ConversationTopics => Set<ConversationTopic>();
    public DbSet<ScheduledMessage> ScheduledMessages => Set<ScheduledMessage>();
    public DbSet<ConversationOwnershipTransfer> ConversationOwnershipTransfers =>
        Set<ConversationOwnershipTransfer>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<MessageUserVisibility> MessageUserVisibilities => Set<MessageUserVisibility>();
    public DbSet<MessageRevision> MessageRevisions => Set<MessageRevision>();
    public DbSet<MessageAttachment> MessageAttachments => Set<MessageAttachment>();
    public DbSet<MessageReaction> MessageReactions => Set<MessageReaction>();
    public DbSet<MessageMention> MessageMentions => Set<MessageMention>();
    public DbSet<ConversationPin> ConversationPins => Set<ConversationPin>();
    public DbSet<MessagingChangeEvent> MessagingChangeEvents => Set<MessagingChangeEvent>();
    public DbSet<ConversationPoll> ConversationPolls => Set<ConversationPoll>();
    public DbSet<ConversationChecklist> ConversationChecklists => Set<ConversationChecklist>();
    public DbSet<ConversationChecklistItem> ConversationChecklistItems => Set<ConversationChecklistItem>();
    public DbSet<ConversationChecklistPersonalState> ConversationChecklistPersonalStates => Set<ConversationChecklistPersonalState>();
    public DbSet<ConversationPollOption> ConversationPollOptions => Set<ConversationPollOption>();
    public DbSet<ConversationPollVote> ConversationPollVotes => Set<ConversationPollVote>();
    public DbSet<ConversationPollSelection> ConversationPollSelections => Set<ConversationPollSelection>();
    public DbSet<ConversationQuizAnswer> ConversationQuizAnswers => Set<ConversationQuizAnswer>();
    public DbSet<MessagingRealtimeOutboxMessage> MessagingRealtimeOutboxMessages =>
        Set<MessagingRealtimeOutboxMessage>();
    public DbSet<PersonalCommunicationGrant> PersonalCommunicationGrants =>
        Set<PersonalCommunicationGrant>();
    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();
    public DbSet<UserContact> UserContacts => Set<UserContact>();
    public DbSet<MessagingPrivacySettings> MessagingPrivacySettings => Set<MessagingPrivacySettings>();
    public DbSet<AbuseReport> AbuseReports => Set<AbuseReport>();
    public DbSet<ModerationCase> ModerationCases => Set<ModerationCase>();
    public DbSet<ModerationAction> ModerationActions => Set<ModerationAction>();
    public DbSet<ModerationEvidenceAttachment> ModerationEvidenceAttachments =>
        Set<ModerationEvidenceAttachment>();
    public DbSet<SafetyIncident> SafetyIncidents => Set<SafetyIncident>();
    public DbSet<GuardianRelation> GuardianRelations => Set<GuardianRelation>();
    public DbSet<MakanApp.Domain.Organization.Organization> Organizations => Set<MakanApp.Domain.Organization.Organization>();
    public DbSet<SchoolPeopleImportReceipt> SchoolPeopleImportReceipts => Set<SchoolPeopleImportReceipt>();
    public DbSet<OrganizationPerson> OrganizationPersons => Set<OrganizationPerson>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<RoleAssignment> RoleAssignments => Set<RoleAssignment>();
    public DbSet<OrganizationMembershipOperation> OrganizationMembershipOperations => Set<OrganizationMembershipOperation>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<PlatformRole> PlatformRoles => Set<PlatformRole>();
    public DbSet<PlatformPermission> PlatformPermissions => Set<PlatformPermission>();
    public DbSet<PlatformRolePermission> PlatformRolePermissions => Set<PlatformRolePermission>();
    public DbSet<PlatformRoleAssignment> PlatformRoleAssignments => Set<PlatformRoleAssignment>();
    public DbSet<AdminAuditLog> AdminAuditLogs => Set<AdminAuditLog>();
    public DbSet<PlatformProvisioningRequest> PlatformProvisioningRequests => Set<PlatformProvisioningRequest>();
    public DbSet<MakanApp.Domain.Knowledge.EducationalSource> EducationalSources => Set<MakanApp.Domain.Knowledge.EducationalSource>();
    public DbSet<MakanApp.Domain.Knowledge.EducationalSourceVersion> EducationalSourceVersions => Set<MakanApp.Domain.Knowledge.EducationalSourceVersion>();
    public DbSet<MakanApp.Domain.Knowledge.EducationalSourceAllocation> EducationalSourceAllocations => Set<MakanApp.Domain.Knowledge.EducationalSourceAllocation>();
    public DbSet<FileAsset> FileAssets => Set<FileAsset>();
    public DbSet<ReportExportJob> ReportExportJobs => Set<ReportExportJob>();
    public DbSet<MakanApp.Domain.Notification.Notification> Notifications => Set<MakanApp.Domain.Notification.Notification>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<PushDeviceRegistration> PushDeviceRegistrations => Set<PushDeviceRegistration>();
    public DbSet<NotificationDeliveryAttempt> NotificationDeliveryAttempts => Set<NotificationDeliveryAttempt>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MakanDbContext).Assembly);
        // SQL Server نوع Kind را ذخیره نمی‌کند؛ مرز دامنهٔ قرارداد و رزرو همیشه UTC است.
        var utcConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
            value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        var foundationUtcTypes = new HashSet<Type> {
            typeof(PersonalClassRequestRevision),
            typeof(AddressBookEntry), typeof(ContactSyncDevice), typeof(ContactSyncOperation), typeof(AccountDeletionRequest), typeof(AccountDeletionStep), typeof(MakanApp.Domain.Knowledge.AccountDeletionKnowledgePurge), typeof(PhoneChangeRequest),
            typeof(MakanApp.Domain.Support.SupportTicket), typeof(MakanApp.Domain.Support.SupportTicketMessage),
            typeof(SchoolApplication), typeof(SchoolApplicationRevision), typeof(SchoolApplicationDecision), typeof(SchoolApplicationOperation), typeof(SchoolApplicationHistory),
            typeof(MakanApp.Domain.Intelligence.AssistantContextSelection)
        };
        foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(t => t.ClrType.Namespace == "MakanApp.Domain.Commerce"
            || foundationUtcTypes.Contains(t.ClrType)
            || t.ClrType == typeof(PersonalClassAcademicGrant) || t.ClrType == typeof(PersonalClassRequest) || t.ClrType == typeof(PersonalClassJoinRequest) || t.ClrType == typeof(PersonalClassManagerTransfer) || t.ClrType == typeof(PersonalClass) || t.ClrType == typeof(PersonalClassInvitation) || t.ClrType == typeof(PersonalClassParticipant)))
            foreach (var property in entity.GetProperties().Where(p => (p.ClrType == typeof(DateTime) || p.ClrType == typeof(DateTime?)) && p.Name.EndsWith("Utc", StringComparison.Ordinal)))
                property.SetValueConverter(utcConverter);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        return SaveChangesAsync(acceptAllChangesOnSuccess).GetAwaiter().GetResult();
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnsureAdminAuditIsAppendOnly();
        var relevant = CommercialEnforcementEnabled && ChangeTracker.Entries().Any(MakanApp.Infrastructure.Commerce.CommercialWritePolicy.IsRelevant);
        await using var transaction = relevant && Database.CurrentTransaction is null
            ? await Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken) : null;
        if (relevant) await MakanApp.Infrastructure.Commerce.CommercialWritePolicy.EnsureAsync(this,
            (timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime, cancellationToken);
        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return result;
    }

    internal bool CommercialEnforcementEnabled => commercialOptions?.EnforcementEnabled ?? true;

    private void EnsureAdminAuditIsAppendOnly()
    {
        if (ChangeTracker.Entries().Any(e => e.Entity is SchoolApplicationRevision or SchoolApplicationDecision or SchoolApplicationOperation or SchoolApplicationHistory or SchoolOfferingOperation or
            PersonalClassRequestRevision or PersonalClassRequestRevisionEvent or SchoolPeopleImportReceipt or
            ContactSyncOperation or MakanApp.Domain.Support.SupportTicketOperation or MakanApp.Domain.Support.SupportTicketMessage && e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("نسخه، تصمیم، پیام و رسیدهای عملیاتی این foundation فقط قابل افزودن هستند.");
        if (ChangeTracker.Entries().Any(e => e.Entity is Payment or PaymentAttemptEvent && e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("رسید و تاریخچهٔ پرداخت فقط قابل افزودن است.");
        if (ChangeTracker.Entries<OrganizationMembershipOperation>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("رسید مدیریت عضویت فقط قابل افزودن است.");
        if (ChangeTracker.Entries().Any(e => e.Entity is MakanApp.Domain.Knowledge.AiSourceSelectionOperation or MakanApp.Domain.Knowledge.AiSourceSelectionPin
            && e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("سابقهٔ انتخاب نسخهٔ منبع فقط قابل افزودن است.");
        if (ChangeTracker.Entries().Any(e => e.Entity is UsageLedgerEntry or SubscriptionAmendment && e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("سابقهٔ مصرف و اصلاح قرارداد فقط قابل افزودن است.");
        if (ChangeTracker.Entries<CommunicationAgeVerification>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("شاهد تأیید سن فقط قابل افزودن است.");
        if (ChangeTracker.Entries<AdminAuditLog>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("رویداد ممیزی مدیریتی فقط قابل افزودن است.");
        }
    }
}
