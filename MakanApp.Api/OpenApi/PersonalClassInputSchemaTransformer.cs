using MakanApp.Application.Assessment;
using MakanApp.Domain.Assessment;
using Microsoft.AspNetCore.OpenApi;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace MakanApp.Api.OpenApi;

public sealed class PersonalClassInputSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
        schema.Required ??= new HashSet<string>();
        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        var type = context.JsonTypeInfo.Type;
        // collection دوم همان DTO در .NET 9 ممکن است items خالی بگیرد؛ schema همان نوع واقعی reuse می‌شود.
        if (type == typeof(MakanApp.Application.Platform.PlatformClassDetail) &&
            schema.TryGetEditableProperty("activeTeachers", out var teachers) &&
            schema.TryGetEditableProperty("activeLearners", out var learners))
            learners.Items = teachers.Items;
        schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
        schema.Required ??= new HashSet<string>();
        var personal = type.Namespace == "MakanApp.Application.Academic" && type.Name.Contains("PersonalClass", StringComparison.Ordinal);
        var assessment = type.Namespace == "MakanApp.Application.Assessment";
        var school = type == typeof(MakanApp.Application.Academic.UpdateClassSettingsCommand) ||
            type == typeof(MakanApp.Application.Academic.CreateClassCommand) || type == typeof(MakanApp.Application.Academic.EndEnrollmentCommand) ||
            type == typeof(MakanApp.Application.Academic.EndTeacherAssignmentCommand);
        var schoolMembership = type.Namespace == "MakanApp.Application.Organization" && type.Name is
            "GrantSchoolRoleCommand" or "ChangeSchoolRoleCommand" or "EndSchoolRoleCommand" or "EndSchoolMembershipCommand";
        var academy = type.Name is "CreateAcademicPeriodCommand" or "UpdateAcademicPeriodCommand" or "CreateCourseCommand" or
            "UpdateCourseCommand" or "AcademicLifecycleCommand" or "UpdateSchoolSettingsCommand" or "CreateSessionCommand" or "UpdateSessionCommand";
        if ((!personal && !assessment && !school && !schoolMembership && !academy) || !(type.Name.EndsWith("Command", StringComparison.Ordinal) || type.Name.EndsWith("Input", StringComparison.Ordinal) || type.Name.EndsWith("Query", StringComparison.Ordinal))) return Task.CompletedTask;
        foreach (var name in schema.Properties.Keys.ToArray())
        {
            if (!schema.TryGetEditableProperty(name, out var field)) continue;
            switch (name)
            {
                case "title": Text(field, 1, 200); break;
                case "rules" when type.Name is "UpdatePersonalClassSettingsCommand" or "PersonalClassRequestInput" or "UpdateSchoolSettingsCommand":
                    Text(field, 0, MakanApp.Domain.Academic.PersonalClass.MaximumRulesLength); break;
                case "physicalLocation": Text(field, 0, MakanApp.Domain.Academic.Session.MaximumPhysicalLocationLength); break;
                case "name" when type.Name == "UpdateSchoolSettingsCommand": Text(field, 1, 200); break;
                case "address" when type.Name == "UpdateSchoolSettingsCommand": Text(field, 0, 500); break;
                case "purpose": Text(field, 1, 2000); break;
                case "description": Text(field, type.Name.Contains("Assignment", StringComparison.Ordinal) ? 1 : 0, personal || academy ? 4000 : 10000); break;
                case "reason": Text(field, 1, 500); break;
                case "correctionReason": Text(field, 1, EvaluationRevision.MaximumCorrectionReasonLength); break;
                case "prompt": Text(field, 1, QuestionVersion.MaximumPromptLength); break;
                case "text" when type == typeof(ExamQuestionOptionCommand): Text(field, 1, QuestionOption.MaximumTextLength); break;
                case "answerText": Text(field, 0, SubmissionAttempt.MaximumAnswerLength); break;
                case "textAnswer": field.MaxLength = AnswerRevision.MaximumTextAnswerLength; break;
                case "learnerFeedback": case "guardianVisibleFeedback": case "teacherPrivateNote": case "evaluatorPrivateNote": Text(field, 0, 10000); break;
                case "capacity": case "suggestedCapacity": case "durationMinutes": case "maxAttempts": case "maximumCount": case "maximumTotalBytes": field.Minimum = System.Convert.ToString(1, System.Globalization.CultureInfo.InvariantCulture); break;
                case "order": field.Minimum = System.Convert.ToString(1, System.Globalization.CultureInfo.InvariantCulture); break;
                case "maxScore": case "score": case "awardedScore":
                    field.Minimum = System.Convert.ToString(name == "maxScore" || name == "score" && type.Name.Contains("Question", StringComparison.Ordinal) ? .01m : 0, System.Globalization.CultureInfo.InvariantCulture);
                    field.Maximum = System.Convert.ToString(AssignmentVersion.MaximumScoreValue, System.Globalization.CultureInfo.InvariantCulture); field.MultipleOf = .01m;
                    field.Description = "حداکثر دو رقم اعشار؛ سقف واقعی نمرهٔ ارزیابی از AssignmentVersion یا QuestionVersion تثبیت‌شده گرفته می‌شود، نه مقدار جهانی ۲۰.";
                    if (type == typeof(CreateExamDraftCommand) || type == typeof(UpdateExamDraftCommand))
                    {
                        field.Minimum = System.Convert.ToString(ExamVersion.MinimumScoreValue, System.Globalization.CultureInfo.InvariantCulture); field.Maximum = System.Convert.ToString(ExamVersion.MaximumScoreValue, System.Globalization.CultureInfo.InvariantCulture);
                        field.Description = "سقف نسخه جدید آزمون بین ۱ و ۱۰۰ با حداکثر دو رقم اعشار؛ داده تاریخی بدون بازنویسی حفظ می‌شود.";
                    }
                    else if (type == typeof(AddExamQuestionCommand) || type == typeof(UpdateExamQuestionCommand))
                    {
                        field.Minimum = System.Convert.ToString(.01m, System.Globalization.CultureInfo.InvariantCulture); field.Maximum = System.Convert.ToString(ExamVersion.MaximumScoreValue, System.Globalization.CultureInfo.InvariantCulture);
                        field.Description = "وزن سؤال بین ۰٫۰۱ و MaxScore همان نسخه؛ مجموع وزن‌ها فقط هنگام Publish باید دقیقاً با MaxScore برابر باشد.";
                    }
                    break;
                case "attachmentFileIds": field.MaxItems = 20; field.UniqueItems = true; break;
                case "options": field.Description = "سؤال ObjectiveSingleChoice حداقل دو گزینه، دقیقاً یک پاسخ صحیح، ترتیب یکتا و متن‌های غیرتکراری لازم دارد؛ سؤال Descriptive گزینه ندارد. سقف تعداد حدسی تعریف نشده است."; break;
                case "allowedContentTypes": field.Description = "هنگام فعال‌بودن پیوست باید حداقل یک MIME معتبر و مجاز Storage تعیین شود؛ مجوز نهایی از policy سؤال است."; break;
                case "page": field.Minimum = System.Convert.ToString(1, System.Globalization.CultureInfo.InvariantCulture); field.Maximum = System.Convert.ToString(personal ? 1_000_000 : 100_000, System.Globalization.CultureInfo.InvariantCulture); field.Default = JsonValue.Create(1); break;
                case "pageSize": field.Minimum = System.Convert.ToString(1, System.Globalization.CultureInfo.InvariantCulture); field.Maximum = System.Convert.ToString(100, System.Globalization.CultureInfo.InvariantCulture); field.Default = JsonValue.Create(personal ? 30 : 25); break;
                case "search": field.MaxLength = 200; break;
                case "dueAtUtc": field.Description = "UTC با پسوند Z و پس از زمان جاری سرور؛ deadline هنگام ساخت/ویرایش دوباره بررسی می‌شود."; field.Format = "date-time"; break;
                case "availableFromUtc": case "availableUntilUtc": field.Description = "UTC با پسوند Z؛ پایان بازه باید بعد از آغاز باشد. زمان دستگاه authority نیست."; field.Format = "date-time"; break;
            }
            if (name.Contains("Version", StringComparison.Ordinal) && field.Type == JsonSchemaType.String)
            { field.Format = "byte"; field.Description = "Base64 استاندارد rowversion هشت‌بایتی؛ نسخهٔ کهنه conflict می‌دهد."; }
            if (name == "clientOperationId") field.Description = "UUID غیرخالیِ قصد عملیات؛ در retry همان شناسه و همان payload را نگه دارید؛ payload متفاوت conflict دارد.";
        }
        if (type == typeof(MakanApp.Application.Academic.UpdatePersonalClassSettingsCommand))
        {
            schema.Required.Remove("description");
            schema.Required.Remove("rules");
        }
        Required(schema, type.Name switch
        {
            "GrantSchoolRoleCommand" => ["role", "clientOperationId", "expectedMembershipVersion", "reason"],
            "ChangeSchoolRoleCommand" => ["toRole", "clientOperationId", "expectedMembershipVersion", "expectedRoleVersion", "reason"],
            "EndSchoolRoleCommand" => ["clientOperationId", "expectedMembershipVersion", "expectedRoleVersion", "reason"],
            "EndSchoolMembershipCommand" => ["clientOperationId", "expectedVersion", "reason"],
            "UpdateAcademicPeriodCommand" => ["title", "startDate", "endDate", "expectedVersion"],
            "UpdateCourseCommand" => ["title", "expectedVersion"],
            "AcademicLifecycleCommand" => ["expectedVersion", "reason"],
            "UpdateSchoolSettingsCommand" => ["name", "expectedVersion"],
            "UpdateClassSettingsCommand" => ["title", "capacity", "expectedVersion", "reason"],
            "CreateClassCommand" => ["academicPeriodId", "courseId", "title", "capacity", "activateImmediately", "clientOperationId"],
            "EndTeacherAssignmentCommand" => ["expectedVersion"],
            "EndEnrollmentCommand" => ["finalStatus"],
            "UpdatePersonalClassSettingsCommand" => ["expectedVersion", "title", "purpose"],
            "PersonalClassRequestInput" => ["title", "purpose", "suggestedCapacity"],
            "CreatePersonalClassRequestCommand" => ["clientOperationId", "details"],
            "EditPersonalClassRequestCommand" => ["expectedVersion", "details"],
            "CreateAssignmentDraftCommand" => ["title", "description", "dueAtUtc", "maxAttempts", "maxScore"],
            "UpdateAssignmentDraftCommand" => ["title", "description", "dueAtUtc", "maxAttempts", "maxScore", "expectedAssignmentRowVersion", "expectedVersionRowVersion"],
            "CreateExamDraftCommand" => ["title", "availableFromUtc", "availableUntilUtc", "durationMinutes", "maxAttempts", "maxScore", "randomizationPolicy"],
            "UpdateExamDraftCommand" => ["title", "availableFromUtc", "availableUntilUtc", "durationMinutes", "maxAttempts", "maxScore", "randomizationPolicy", "expectedVersionRowVersion"],
            "AddExamQuestionCommand" => ["order", "type", "prompt", "score", "expectedVersionRowVersion"],
            "UpdateExamQuestionCommand" => ["order", "type", "prompt", "score", "expectedVersionRowVersion", "expectedQuestionRowVersion"],
            _ => []
        });
        return Task.CompletedTask;
    }
    private static void Text(OpenApiSchema field, int min, int max)
    {
        field.MinLength = min; field.MaxLength = null;
        // maxLength روی متن خام، فاصله‌های ابتدا/انتها را هم می‌شمارد؛ Domain طول Trimشده را محدود می‌کند.
        field.Pattern = "^\\s*" + (min == 0 ? "(?:" : "") + "(?:\\S|\\S[\\s\\S]{0," + (max - 2) + "}\\S)" + (min == 0 ? ")?" : "") + "\\s*$";
        field.Description = "محدودیت طول پس از Trim اعمال می‌شود؛ فیلد اجباری نباید فقط whitespace باشد.";
        (field.Extensions ??= new Dictionary<string, IOpenApiExtension>())["x-normalization"] = new JsonNodeExtension(JsonValue.Create("trim"));
        field.Extensions["x-normalized-max-length"] = new JsonNodeExtension(JsonValue.Create(max));
    }
    private static void Required(OpenApiSchema schema, string[] names)
    { foreach (var name in names) if (schema.Properties?.ContainsKey(name) == true) (schema.Required ??= new HashSet<string>()).Add(name); }
}
