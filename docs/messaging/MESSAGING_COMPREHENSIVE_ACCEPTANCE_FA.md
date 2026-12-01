# پذیرش جامع Messenger و People Discovery

مبنای شروع `1280fcbaf31946815951def7f73f3bfc43b680c7` روی `feature/product-v6-backend-alignment` بود. این گزارش فقط اجرای ثبت‌شده را بیان می‌کند: Unit=1550، Integration=2329، Architecture=16، مجموع=3895؛ دو دور نهایی بدون Failed/Skipped و با fingerprint یکسان کد و تست‌ها. اجرای توسعهٔ اولیه نیز جدا در شواهد خصوصی باقی است؛ جای دو دور نهایی را نمی‌گیرد.

نتیجهٔ ماتریس‌ها: D01–D18 برابر ۱۸/۱۸ PASS محلی؛ M01–M60 برابر ۶۰/۶۰ PASS محلی، Failed=0، Blocked=0 و N/A=0 در دامنهٔ همین سناریوهای Backend. Browser/دریافت Push روی دستگاه/تماس LiveKit بیرون این ۶۰ سناریوی Backend هستند و پذیرش آن‌ها از این جدول نتیجه نمی‌شود. Browser Acceptance=BLOCKED چون workspace مجاز Frontend وجود ندارد؛ P3 زیرساختی همچنان Deferred است.

## Directory — D01–D18

عدم کشف حساب Suspended/Incomplete، Block و شمارهٔ خصوصی PASS امنیتی است. Person بدون User حساب پیام‌رسان نیست. علت نقص query قدیمی به‌صورت LOCAL_SQL_REPRODUCED اثبات شده؛ علت نهایی رخداد بیرونی بدون درخواست/نسخه/مجوز واقعی UNKNOWN باقی است.

| شناسه | انتظار | تست واقعی | نتیجه |
|---|---|---|---|
| D01 | Username دقیق | [`DiscoveryNormalizationFindsPersianProfileNameEvenWhenDisplayNameIsDifferentAndCreatesDirect`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D02 | بخشی از Username | [`DiscoveryNormalizationFindsPersianProfileNameEvenWhenDisplayNameIsDifferentAndCreatesDirect`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D03 | نام کامل فارسی | [`DiscoveryNormalizationFindsPersianProfileNameEvenWhenDisplayNameIsDifferentAndCreatesDirect`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D04 | نام خانوادگی | [`DiscoveryNormalizationFindsPersianProfileNameEvenWhenDisplayNameIsDifferentAndCreatesDirect`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D05 | ی/ي و ک/ك | [`DiscoveryNormalizationFindsPersianProfileNameEvenWhenDisplayNameIsDifferentAndCreatesDirect`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D06 | Case نام کاربری | [`DiscoveryNormalizationFindsPersianProfileNameEvenWhenDisplayNameIsDifferentAndCreatesDirect`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D07 | فاصله اضافی و @ | [`DiscoveryNormalizationFindsPersianProfileNameEvenWhenDisplayNameIsDifferentAndCreatesDirect`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D08 | شماره مجاز | [`PhoneDiscoveryIsExactOneWayAndIndependentFromPhoneVisibility`](../../tests/MakanApp.IntegrationTests/MessagingContactsPrivacyDiscoveryEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| D09 | شماره خصوصی همان پاسخ عدم کشف | [`PhoneDiscoveryIsExactOneWayAndIndependentFromPhoneVisibility`](../../tests/MakanApp.IntegrationTests/MessagingContactsPrivacyDiscoveryEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| D10 | Block دوطرفه | [`DiscoveryZeroWidthSpaceWorkspaceAndBlockKeepIndependentPolicies`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D11 | حساب Suspended حذف شود | [`DiscoveryPagingExcludesSuspendedAndIncompleteProfilesBeforeStableOrdering`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D12 | پروفایل ناقص حذف شود | [`DiscoveryPagingExcludesSuspendedAndIncompleteProfilesBeforeStableOrdering`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D13 | Person بدون User حساب جعلی نشود | [`DiscoveryUnlinkedPersonIsNotAnAccountAndLinkedPersonUsesUserId`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D14 | Person متصل با UserId واقعی | [`DiscoveryUnlinkedPersonIsNotAnAccountAndLinkedPersonUsesUserId`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D15 | Paging پایدار و فیلتر قبل صفحه‌بندی | [`DiscoveryPagingExcludesSuspendedAndIncompleteProfilesBeforeStableOrdering`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D16 | تغییر Workspace | [`DiscoveryZeroWidthSpaceWorkspaceAndBlockKeepIndependentPolicies`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs) | PASS — HTTP/SQL ایزوله |
| D17 | بدون اشتراک و سن نامشخص | [`CurrentPolicyAllowsDiscoveryAndDirectIndependentOfAge`](../../tests/MakanApp.IntegrationTests/MessagingChildSafetyPolicyEndpointsTests.cs)؛ [`VerifiedPersonalAdultsDiscoverContactAndConcurrentlyCreateOneDirectWithoutSchool`](../../tests/MakanApp.IntegrationTests/PlatformAuthorizationPersonalDirectoryTests.cs) | PASS — HTTP/SQL ایزوله |
| D18 | انتخاب نتیجه و Direct واقعی | [`DiscoveryNormalizationFindsPersianProfileNameEvenWhenDisplayNameIsDifferentAndCreatesDirect`](../../tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs)؛ [`ComprehensiveDiscoveryContactDirectSendReceiveAndPeerReadUseActualHttpAndSignalR`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — HTTP/SQL ایزوله |

## Messenger — M01–M60

هر لینک به تستی اشاره می‌کند که در هر دو دور نهایی واقعاً اجرا شده است. «پذیرش تکمیلی HTTP/SQL» از ابزار خصوصی همین مرحله با همان MakanAppWebApplicationFactory و دیتابیس ایزوله است و در شمار Unit/Integration جمع نشده است. رکورد امن آن فقط stage/status/code/count دارد؛ Token، شماره، متن پیام، مسیر storage یا credential خروجی داده نشده است.

| شناسه | سناریو | شاهد اجرا | نتیجه |
|---|---|---|---|
| M01 | کشف حساب و ایجاد Direct | [`ComprehensiveDiscoveryContactDirectSendReceiveAndPeerReadUseActualHttpAndSignalR`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — محلی |
| M02 | Direct تکراری بدون گفتگو تکراری | [`ConcurrentStartsCreateExactlyOneConversation`](../../tests/MakanApp.IntegrationTests/MessagingEndpointsTests.cs) | PASS — محلی |
| M03 | متن فارسی | [`ComprehensiveDiscoveryContactDirectSendReceiveAndPeerReadUseActualHttpAndSignalR`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — محلی |
| M04 | متن طولانی معتبر | پذیرش تکمیلی HTTP/SQL: `M04_LONG_PERSIAN_TEXT` | PASS — محلی |
| M05 | رد متن خالی و نامعتبر | پذیرش تکمیلی HTTP/SQL: `M05_TOO_LONG`؛ پذیرش تکمیلی HTTP/SQL: `M05_EMPTY` | PASS — محلی |
| M06 | دریافت گیرنده | [`ComprehensiveDiscoveryContactDirectSendReceiveAndPeerReadUseActualHttpAndSignalR`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — محلی |
| M07 | History پس از ورود تازه | پذیرش تکمیلی HTTP/SQL: `M07_M59_FRESH_LOGIN_PRESERVES_HISTORY` | PASS — محلی |
| M08 | Reply مجاز | [`ReplyWithinConversationWorksAndDeletedSourceUsesSafePlaceholder`](../../tests/MakanApp.IntegrationTests/MessagingAdvancedMutationEndpointsTests.cs) | PASS — محلی |
| M09 | Forward مجاز | [`ForwardCreatesNewMessageAndUnauthorizedSourceIsConcealed`](../../tests/MakanApp.IntegrationTests/MessagingAdvancedMutationEndpointsTests.cs) | PASS — محلی |
| M10 | Edit با نسخه جاری | [`TextEditPersistsRevisionPreservesIdentityAndDoesNotExposeOldText`](../../tests/MakanApp.IntegrationTests/MessagingAdvancedMutationEndpointsTests.cs) | PASS — محلی |
| M11 | Edit نسخه کهنه | [`StaleEditAndEditByAnotherParticipantAreRejected`](../../tests/MakanApp.IntegrationTests/MessagingAdvancedMutationEndpointsTests.cs) | PASS — محلی |
| M12 | Delete خصوصی و عمومی | [`DeleteForMeIsIdempotentPrivateAndReplyUsesUnavailablePlaceholder`](../../tests/MakanApp.IntegrationTests/MessagingBehaviorHardeningEndpointsTests.cs)؛ [`SenderDeleteProducesSafeTombstoneAndDeletedMessageCannotBeEdited`](../../tests/MakanApp.IntegrationTests/MessagingAdvancedMutationEndpointsTests.cs) | PASS — محلی |
| M13 | Reaction و حذف | [`ReactionIsUniqueChangeableRemovableAndRemovedParticipantCannotReact`](../../tests/MakanApp.IntegrationTests/MessagingAdvancedInteractionEndpointsTests.cs) | PASS — محلی |
| M14 | Pin و Unpin | [`GroupPinRequiresOwnerOrAdminAndPinnedDeletedMessageRemainsIdentifiable`](../../tests/MakanApp.IntegrationTests/MessagingAdvancedInteractionEndpointsTests.cs) | PASS — محلی |
| M15 | Read/Delivered و unread | [`PeerReceiptRequiresPeerReadNotAcceptedDeliveredOrOwnReadAndSurvivesReconnect`](../../tests/MakanApp.IntegrationTests/MessagingP1ReadReceiptEndpointsTests.cs)؛ [`TwoAuthenticatedSessionsShareReadManualUnreadAndPrivateConversationState`](../../tests/MakanApp.IntegrationTests/MessagingP1MultiDeviceAcceptanceTests.cs) | PASS — محلی |
| M16 | Upload PDF | [`MediaReviewActualProviderApprovedBytesReachRealtimeDeltaAndAuthorizedReceiver`](../../tests/MakanApp.IntegrationTests/MessagingMediaReviewAcceptanceTests.cs) | PASS — محلی |
| M17 | Upload JPEG/PNG | [`MediaReviewActualProviderApprovedBytesReachRealtimeDeltaAndAuthorizedReceiver`](../../tests/MakanApp.IntegrationTests/MessagingMediaReviewAcceptanceTests.cs) | PASS — محلی |
| M18 | نام فارسی فایل | [`MediaReviewActualProviderApprovedBytesReachRealtimeDeltaAndAuthorizedReceiver`](../../tests/MakanApp.IntegrationTests/MessagingMediaReviewAcceptanceTests.cs) | PASS — محلی |
| M19 | فایل تنها | [`MediaReviewActualProviderApprovedBytesReachRealtimeDeltaAndAuthorizedReceiver`](../../tests/MakanApp.IntegrationTests/MessagingMediaReviewAcceptanceTests.cs) | PASS — محلی |
| M20 | متن همراه فایل | [`MediaReviewActualProviderApprovedBytesReachRealtimeDeltaAndAuthorizedReceiver`](../../tests/MakanApp.IntegrationTests/MessagingMediaReviewAcceptanceTests.cs) | PASS — محلی |
| M21 | PendingReview بدون تحویل | [`ComprehensiveManualReviewApprovalIsRequiredBeforeRecipientCanReceiveAndDownloadBytes`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — محلی |
| M22 | Approve مجاز و ارسال همان فایل | [`ComprehensiveManualReviewApprovalIsRequiredBeforeRecipientCanReceiveAndDownloadBytes`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — محلی |
| M23 | رد فایل Rejected | [`MediaReviewRejectedFileStaysDeniedWithoutDuplicateCasesOrBindings`](../../tests/MakanApp.IntegrationTests/MessagingMediaReviewAcceptanceTests.cs) | PASS — محلی |
| M24 | دانلود مجاز | [`ComprehensiveManualReviewApprovalIsRequiredBeforeRecipientCanReceiveAndDownloadBytes`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — محلی |
| M25 | دانلود نامجاز | [`AnotherUsersFileCannotBeAttachedByKnowingItsId`](../../tests/MakanApp.IntegrationTests/MessagingAdvancedInteractionEndpointsTests.cs)؛ [`RemovedGroupOrChannelMemberLosesFilesMutationsDeltaSearchAndRealtime`](../../tests/MakanApp.IntegrationTests/MessagingP0GroupChannelAcceptanceTests.cs) | PASS — محلی |
| M26 | فایل نامعتبر و بزرگ | [`FileAcceptanceBoundaryUnicodeAndDuplicateNamesNeverOverwriteBytes`](../../tests/MakanApp.IntegrationTests/FileAcceptanceTests.cs)؛ [`ClaimedImageWithInvalidSignatureIsRejectedBeforeMetadataCreation`](../../tests/MakanApp.IntegrationTests/FileStorageEndpointsTests.cs) | PASS — محلی |
| M27 | گروه و عضویت | [`ComprehensiveGroupInvitationRequiresAcceptanceAndLeaveRemovesFutureAccess`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — محلی |
| M28 | دعوت، قبول، رد و لغو | [`GroupCreationIsIdempotentAndReturnsOwnerAndPendingInitialInvitation`](../../tests/MakanApp.IntegrationTests/MessagingGroupChannelEndpointsTests.cs)؛ پذیرش تکمیلی HTTP/SQL: `M28_DECLINE_IS_FINAL`؛ پذیرش تکمیلی HTTP/SQL: `M28_REVOKE_IS_FINAL`؛ پذیرش تکمیلی HTTP/SQL: `M28_ACCEPT_REPLAY` | PASS — محلی |
| M29 | Link و JoinRequest | [`P2ManagementLinkUsesHashAndExplicitAcceptanceWithoutDuplicateUse`](../../tests/MakanApp.IntegrationTests/MessagingP2ManagementEndpointsTests.cs)؛ [`P2ManagementPendingRequestIsNotMembershipAndDuplicateApprovalHasOneEffect`](../../tests/MakanApp.IntegrationTests/MessagingP2ManagementEndpointsTests.cs) | PASS — محلی |
| M30 | نقش و محدودیت عضو | [`AdminCanManageMembersOnlyAndReentryCreatesNewLifecycleRow`](../../tests/MakanApp.IntegrationTests/MessagingGroupChannelEndpointsTests.cs)؛ [`GroupMemberCapabilitiesSeparateTextAndMediaPublishing`](../../tests/MakanApp.IntegrationTests/MessagingBehaviorHardeningEndpointsTests.cs)؛ [`P2OwnRestrictionStateIsPrivateAndReflectsCurrentExpiry`](../../tests/MakanApp.IntegrationTests/MessagingP2RestrictionStateTests.cs) | PASS — محلی |
| M31 | خروج و قطع دسترسی | [`ComprehensiveGroupInvitationRequiresAcceptanceAndLeaveRemovesFutureAccess`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — محلی |
| M32 | انتقال مالکیت | [`OwnerCannotLeaveAndAcceptedTransferIsIdempotentWithExactlyOneOwner`](../../tests/MakanApp.IntegrationTests/MessagingGroupChannelEndpointsTests.cs) | PASS — محلی |
| M33 | انتشار کانال مجاز | [`ComprehensiveChannelAllowsOwnerPublicationAndRejectsOrdinaryMember`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — محلی |
| M34 | رد انتشار کانال نامجاز | [`ComprehensiveChannelAllowsOwnerPublicationAndRejectsOrdinaryMember`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — محلی |
| M35 | همگامی کلاس رسمی | [`OfficialGroupUsesEnrollmentAndAssignmentNotArbitraryMessengerRows`](../../tests/MakanApp.IntegrationTests/MessagingChildSafetyRelationshipEndpointsTests.cs)؛ [`Policy20261101TwoTeachersAndManagerHaveOfficialContentCapabilitiesWithoutOwningRoster`](../../tests/MakanApp.IntegrationTests/MessagingPolicyRevisionOfficialTests.cs) | PASS — محلی |
| M36 | SignalR | [`AuthorizedParticipantReceivesInvalidationAndRecoversDurablyFromDelta`](../../tests/MakanApp.IntegrationTests/MessagingRealtimeEndpointsTests.cs) | PASS — محلی |
| M37 | قطع و اتصال | [`ComprehensiveConcurrentRetryDisconnectReplayAndPrivacyRevocationHaveNoDuplicateEffect`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — محلی |
| M38 | Delta و cursor | [`DeltaPaginationHasNoSkipsOrDuplicatesAndRejectsForeignCursor`](../../tests/MakanApp.IntegrationTests/MessagingSyncEndpointsTests.cs) | PASS — محلی |
| M39 | دو دستگاه | [`ConcurrentMessagesReceiveUniqueMonotonicSequences`](../../tests/MakanApp.IntegrationTests/MessagingEndpointsTests.cs)؛ [`TwoAuthenticatedSessionsShareReadManualUnreadAndPrivateConversationState`](../../tests/MakanApp.IntegrationTests/MessagingP1MultiDeviceAcceptanceTests.cs) | PASS — محلی |
| M40 | شناسه پیام تکراری | [`ComprehensiveConcurrentRetryDisconnectReplayAndPrivacyRevocationHaveNoDuplicateEffect`](../../tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs) | PASS — محلی |
| M41 | شناسه یکسان و payload متفاوت | [`MessageUsesServerTimePreservesTextAndIsIdempotent`](../../tests/MakanApp.IntegrationTests/MessagingEndpointsTests.cs) | PASS — محلی |
| M42 | Sequence | [`ConcurrentMessagesReceiveUniqueMonotonicSequences`](../../tests/MakanApp.IntegrationTests/MessagingEndpointsTests.cs) | PASS — محلی |
| M43 | اثر Outbox تکراری | [`DurableOutboxPersistsProcessesOnceAndConcurrentProcessorsDoNotDuplicate`](../../tests/MakanApp.IntegrationTests/NotificationEndpointsTests.cs)؛ [`BoundedNotificationBatchAndDuplicateSendRaceKeepOneLogicalNotification`](../../tests/MakanApp.IntegrationTests/MessagingP1PerformanceAcceptanceTests.cs) | PASS — محلی |
| M44 | لغو عضویت هنگام ارسال | [`P2ChecklistRemovalRacingMutationAlwaysRevokesFutureWrites`](../../tests/MakanApp.IntegrationTests/MessagingP2ChecklistConcurrencyTests.cs)؛ پذیرش تکمیلی HTTP/SQL: `M44_MEMBERSHIP_REVOKED_DURING_SEND` | PASS — محلی |
| M45 | Recovery و batch محدود | [`OutboxNormalBatchClaimsAtMostFiftyAndLeavesFollowingWorkUnclaimed`](../../tests/MakanApp.IntegrationTests/OperationsWorkerRecoveryTests.OutboxHardening.cs)؛ [`OutboxCancellationRollsBackBusinessEffectAndNewScopeRecoversDurableClaim`](../../tests/MakanApp.IntegrationTests/OperationsWorkerRecoveryTests.cs)؛ [`RepairUsesScopedReadCommittedAfterCompletedSerializableTransactionOnSameConnection`](../../tests/MakanApp.IntegrationTests/OperationsWorkerRecoveryTests.cs) | PASS — محلی |
| M46 | Block/Unblock | [`BlockIsDirectionalIdempotentAndReauthorizesOfflineDirectSend`](../../tests/MakanApp.IntegrationTests/MessagingSafetyEndpointsTests.cs)؛ [`DeletingContactPreservesDirectHistoryAndUnblockDoesNotRestoreContact`](../../tests/MakanApp.IntegrationTests/MessagingContactsPrivacyDiscoveryEndpointsTests.cs) | PASS — محلی |
| M47 | Report و Moderation | [`ReportIsIdempotentMinimalEvidenceAndSurvivesMessageMutation`](../../tests/MakanApp.IntegrationTests/MessagingSafetyEndpointsTests.cs)؛ [`ReportEvidenceIsNotAvailableToOutsiderManagerGroupOwnerOrPublicModerationRoute`](../../tests/MakanApp.IntegrationTests/MessagingSafetyEndpointsTests.cs) | PASS — محلی |
| M48 | عدم دسترسی به چت خصوصی | [`NonParticipantCannotReadOrSendAndUnauthenticatedRequestsAreRejected`](../../tests/MakanApp.IntegrationTests/MessagingEndpointsTests.cs) | PASS — محلی |
| M49 | Search و ACL/paging | [`SearchUsesCurrentEditExcludesDeletedRevisionAndPaginatesWithOpaqueCursor`](../../tests/MakanApp.IntegrationTests/MessagingSafetyEndpointsTests.cs) | PASS — محلی |
| M50 | Archive/Mute/Pin خصوصی | [`ArchiveIsPerUserAndDoesNotBlockMessagesOrOtherParticipants`](../../tests/MakanApp.IntegrationTests/MessagingGroupChannelEndpointsTests.cs)؛ [`PersonalMutePinAndManualUnreadRemainPrivateAndReadCursorMonotonic`](../../tests/MakanApp.IntegrationTests/MessagingBehaviorHardeningEndpointsTests.cs) | PASS — محلی |
| M51 | Saved/Folder/Label | [`SavedConversationSupportsTextFileSearchMediaAndIndependentForwardCopy`](../../tests/MakanApp.IntegrationTests/MessagingCompletionEndpointsTests.cs)؛ [`P2PresentationFolderCrudIsOwnerOnlyAndDeletionKeepsConversation`](../../tests/MakanApp.IntegrationTests/MessagingP2PresentationEndpointsTests.cs)؛ [`P2PresentationLabelsUseCanonicalSavedAndConvergeAcrossSessions`](../../tests/MakanApp.IntegrationTests/MessagingP2PresentationEndpointsTests.cs) | PASS — محلی |
| M52 | Typing/Presence/TTL | [`P2EphemeralTypingExpiresWithoutDisconnectAndSendStopsCurrentSessionTyping`](../../tests/MakanApp.IntegrationTests/MessagingP2EphemeralEndpointsTests.cs)؛ [`P2EphemeralPresenceContactsUsesTargetsContactNotViewersContactAndBlockHidesIt`](../../tests/MakanApp.IntegrationTests/MessagingP2EphemeralEndpointsTests.cs) | PASS — محلی |
| M53 | Poll و Quiz | [`P2PollVoteMutationUsesOwnVersionAndExactRetryDoesNotDuplicate`](../../tests/MakanApp.IntegrationTests/MessagingP2PollEndpointsTests.cs)؛ [`P2QuizHidesAnswerUntilOwnFinalVoteAndNeverCreatesEducationalGrade`](../../tests/MakanApp.IntegrationTests/MessagingP2PollEndpointsTests.cs) | PASS — محلی |
| M54 | Checklist concurrent | [`P2ChecklistConcurrentTwoDeviceDoubleCheckHasOneSqlEffect`](../../tests/MakanApp.IntegrationTests/MessagingP2ChecklistConcurrencyTests.cs) | PASS — محلی |
| M55 | Topic routing | [`P2TopicsCreateRetryAndFilteredHistoryUseSameConversation`](../../tests/MakanApp.IntegrationTests/MessagingP2TopicsEndpointsTests.cs)؛ [`P2TopicsConcurrentCloseAndSendHaveOneSerializedOutcome`](../../tests/MakanApp.IntegrationTests/MessagingP2TopicsEndpointsTests.cs) | PASS — محلی |
| M56 | Scheduled/cancel | [`P2ScheduledDoesNotSendEarlyAndDueDispatchCreatesOneMessage`](../../tests/MakanApp.IntegrationTests/MessagingP2ScheduledEndpointsTests.cs)؛ [`P2ScheduledConcurrentCancelAndDispatchCannotBothTakeEffect`](../../tests/MakanApp.IntegrationTests/MessagingP2ScheduledEndpointsTests.cs) | PASS — محلی |
| M57 | Silent و اعلان | [`P2SilentStillPersistsUnreadRealtimeAndInternalNotificationButSuppressesOnlyExternalDelivery`](../../tests/MakanApp.IntegrationTests/MessagingP2SilentEndpointsTests.cs) | PASS — محلی |
| M58 | Workspace و History | [`PersonalOwnershipSurvivesRoleAdditionAndSelectedRoleOrMembershipRemoval`](../../tests/MakanApp.IntegrationTests/PersonalMessagingRoleLifecycleTests.cs)؛ [`SamePairCanHaveDistinctPersonalAndOrganizationConversations`](../../tests/MakanApp.IntegrationTests/MessagingEndpointsTests.cs) | PASS — محلی |
| M59 | Logout و ورود تازه | پذیرش تکمیلی HTTP/SQL: `M59_OLD_SESSION_REVOKED`؛ پذیرش تکمیلی HTTP/SQL: `M07_M59_FRESH_LOGIN_PRESERVES_HISTORY` | PASS — محلی |
| M60 | Cross-user/org | [`OrganizationConversationRejectsCrossOrganizationTarget`](../../tests/MakanApp.IntegrationTests/MessagingEndpointsTests.cs)؛ [`CrossOrganizationFileAttachAndCrossScopeForwardAreRejected`](../../tests/MakanApp.IntegrationTests/MessagingAdvancedInteractionEndpointsTests.cs)؛ [`NonParticipantCannotReadOrSendAndUnauthenticatedRequestsAreRejected`](../../tests/MakanApp.IntegrationTests/MessagingEndpointsTests.cs) | PASS — محلی |

## شش جریان چندمرحله‌ای

۱. Discovery → Contact → Direct → Send → Receive → Peer Read: HTTP/SQL و SignalR واقعی، بدون refresh فرضی UI.
۲. Upload → PendingReview → کارشناس مجاز → MediaApproved → ارسال مجدد صریح → دانلود همان bytes: Manual Provider/Moderation موجود، نه تزریق نتیجهٔ Approved در Store.
۳. Group → Invitation → پذیرش صریح → Send → Leave → قطع دسترسی آینده؛ Pending دعوت عضویت نیست.
۴. Channel → انتشار Owner → رد Member عادی؛ نام کانال به‌تنهایی مجوز Publish نمی‌دهد.
۵. Send/retry موازی → disconnect → reconnect → Delta replay: همان ClientMessageId یک اثر، sequence پایدار و cursor مجاز.
۶. Privacy/Block change → بازبینی مجوز Send و حفظ History مجاز قبلی؛ Unblock مخاطب حذف‌شده را بازنمی‌سازد.

این شش مسیر در `MessagingComprehensiveFlowTests.cs` ثبت‌اند؛ نام دقیق تست در M01/M21/M27/M33/M37/M46 آمده است. سایر قابلیت‌ها audit/reuse شده‌اند و دوباره ساخته نشده‌اند.

## هم‌زمانی و بازیابی

- ۱۰ fixture مستقل revoke حین AI Stream برای Teacher، به‌علاوه Student/Parent/Manager؛ پس از revoke delta/done تازه و completion موفق مجاز نیست.
- ۱۰ fixture مستقل retry/reconnect پیام در تست Comprehensive؛ پیام/unread/sequence تکراری ایجاد نمی‌شود.
- ۱۰ fixture مستقل M44: لغو عضویت توسط Owner در فاصلهٔ Safety evaluation تا commit ارسال، با HTTP واقعی؛ ارسال 403/404 و تعداد پیام صفر است.
- concurrent Close/Vote، Checklist، scheduled cancel/dispatch، Outbox fencing/bounded batch و بازیابی cancellation از تست‌های قبلی همان Regression اجرا شدند؛ هیچ assertion یا timeout برای PASS تضعیف نشد.

برای M04 متن فارسی ۴۰۰۰ نویسه‌ای round-trip شد؛ M05 متن خالی و ۴۰۰۱ نویسه 400 با code اختصاصی گرفت. M28 پذیرش پس از Decline/Revoke دقیقاً 404/CONVERSATION_NOT_FOUND می‌دهد؛ پاسخ 5xx یا خطای ورود PASS شمرده نمی‌شود. M07/M59 پس از logout نشست قدیمی 401 می‌گیرد و نشست تازه همان History را می‌بیند.

Global SaveChanges hook، Outbox موازی، تنظیم pooled Serializable، خاموش‌کردن Safety یا exactly-once فرضی اضافه نشده است. Pub/Sub محلی اثبات Push Runtime روی دستگاه نیست.

## محدودیت عملیاتی

MeliPayamak، private config و Production تغییر نکردند. SQL فقط fixture ایزوله بود؛ سرور و IIS متصل/Deploy نشدند. Publish به علت نبود فایل خصوصی معتبر دو محیط BLOCKED_CONFIGURATION است. [خطاهای Frontend](../frontend-contract/FRONTEND_ERROR_HANDOFF_FA.md) و [علت Discovery](MESSAGING_DISCOVERY_ROOT_CAUSE_FA.md) مرجع اتصال‌اند.
