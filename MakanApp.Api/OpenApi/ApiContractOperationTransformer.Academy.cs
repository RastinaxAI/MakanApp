using MakanApp.Api.Errors;
using MakanApp.Application.Academic;
using MakanApp.Application.Organization;
using Microsoft.OpenApi;

namespace MakanApp.Api.OpenApi;

public sealed partial class ApiContractOperationTransformer
{
    private static void DescribeAcademy(OpenApiOperation operation, string route, string method)
    {
        if (route is "api/v1/academic/periods/{periodId}" or "api/v1/academic/periods/{periodId}/close")
        {
            operation.Summary = method switch { "GET" => "مشخصات ترم", "PATCH" => "ویرایش ترم", _ => "بستن ترم" };
            operation.Description = "مدیر همان سازمان در نشست جاری. ترم بسته در فهرست تاریخی می‌ماند. ترم دارای کلاس باز بسته نمی‌شود.";
            Error(operation, "403", [AcademicErrorCodes.ManagerRoleRequired]);
            Error(operation, "404", [AcademicErrorCodes.AcademicPeriodNotFound]);
            if (method != "GET")
            {
                Error(operation, "400", [AcademicErrorCodes.AcademicPeriodInvalid, SchoolOnboardingErrorCodes.Invalid]);
                Error(operation, "409", [AcademicLifecycleErrorCodes.PeriodClosed, AcademicLifecycleErrorCodes.PeriodDateConflict, AcademicLifecycleErrorCodes.PeriodHasUnresolvedClasses]);
                Error(operation, "412", [AcademicErrorCodes.ConcurrencyConflict]);
            }
        }
        else if (route is "api/v1/academic/courses/{courseId}" or "api/v1/academic/courses/{courseId}/archive")
        {
            operation.Summary = method switch { "GET" => "مشخصات درس", "PATCH" => "ویرایش درس", _ => "بایگانی درس" };
            operation.Description = "مدیر همان سازمان. درس بایگانی‌شده با کلاس‌ها و نتایج قبلی باقی می‌ماند و برای کلاس تازه قابل انتخاب نیست.";
            Error(operation, "403", [AcademicErrorCodes.ManagerRoleRequired]);
            Error(operation, "404", [AcademicErrorCodes.CourseNotFound]);
            if (method != "GET")
            {
                Error(operation, "400", [AcademicErrorCodes.CourseInvalid, SchoolOnboardingErrorCodes.Invalid]);
                Error(operation, "409", [AcademicLifecycleErrorCodes.CourseArchived, AcademicLifecycleErrorCodes.CourseHasUnresolvedClasses,
                    AcademicLifecycleErrorCodes.ClassHasExamAttempts, AcademicLifecycleErrorCodes.ClassHasOpenExams, AcademicLifecycleErrorCodes.ClassHasOpenAssignments,
                    AcademicLifecycleErrorCodes.ClassHasScheduledSessions]);
                Error(operation, "412", [AcademicErrorCodes.ConcurrencyConflict]);
            }
        }
        else if (route is "api/v1/academic/classes/{classId}/complete" or "api/v1/academic/classes/{classId}/archive")
        {
            operation.Summary = route.EndsWith("/archive", StringComparison.Ordinal) ? "بایگانی کلاس سازمانی" : "پایان کلاس سازمانی";
            operation.Description = "مدیر همان آموزشگاه با expectedVersion جاری اقدام می‌کند. مهلت تحویل و آزمون جاری باید تعیین تکلیف شوند. بایگانی به انتشار نتایج نیز نیاز دارد.";
            Error(operation, "400", [AcademicErrorCodes.ClassInvalid, SchoolOnboardingErrorCodes.Invalid]);
            Error(operation, "403", [AcademicErrorCodes.ManagerRoleRequired]);
            Error(operation, "404", [AcademicErrorCodes.ClassNotFound]);
            Error(operation, "409", [AcademicLifecycleErrorCodes.ClassLifecycleConflict, AcademicLifecycleErrorCodes.ClassHasExamAttempts,
                AcademicLifecycleErrorCodes.ClassHasOpenExams, AcademicLifecycleErrorCodes.ClassHasOpenAssignments, AcademicLifecycleErrorCodes.ClassHasScheduledSessions,
                AcademicLifecycleErrorCodes.ClassHasUnreleasedGrades]);
            Error(operation, "412", [AcademicErrorCodes.ConcurrencyConflict]);
        }
        else if (route == "api/v1/organizations/{organizationId}/settings")
        {
            operation.Summary = method == "GET" ? "مشاهدهٔ مشخصات آموزشگاه" : "ویرایش مشخصات آموزشگاه";
            operation.Description = "نشست با نقش فعال مدیر همین سازمان لازم است. PUT فقط فیلدهای شناخته‌شدهٔ مشخصات جاری را می‌پذیرد.";
            Error(operation, "403", [OrganizationErrorCodes.WorkspaceNotAllowed]);
            Error(operation, "404", [OrganizationErrorCodes.OrganizationNotFound]);
            if (method == "PUT")
            {
                Error(operation, "400", [ApiErrorCodes.InvalidRequest, SchoolOnboardingErrorCodes.Invalid]);
                Error(operation, "412", [OrganizationErrorCodes.ConcurrencyConflict]);
            }
        }
        else if (route.StartsWith("api/v1/organization/people/import/", StringComparison.Ordinal))
        {
            var execute = route.EndsWith("/execute", StringComparison.Ordinal);
            operation.Summary = execute ? "اجرای ورود گروهی افراد" : "پیش‌نمایش ورود گروهی افراد";
            if (operation.RequestBody?.Content?.TryGetValue("multipart/form-data", out var multipart) == true)
                multipart.MutableSchema().Required = execute ? new HashSet<string> { "file", "clientOperationId" } : new HashSet<string> { "file" };
            operation.Description = "مدیر سازمان انتخاب‌شده. فایل CSV با UTF-8 و حداکثر ۵۰ ردیف یا ۶۴ کیبی‌بایت. " +
                (execute ? "تمام ردیف‌ها دوباره اعتبارسنجی می‌شوند. clientOperationId و فایل یکسان رسید قبلی را بازمی‌گردانند."
                         : "در پیش‌نمایش شخص، حساب یا دعوت ایجاد نمی‌شود.");
            Error(operation, "400", [SchoolImportErrorCodes.InvalidFile, SchoolOnboardingErrorCodes.Invalid, ApiErrorCodes.InvalidRequest]);
            Error(operation, "403", [OrganizationErrorCodes.WorkspaceNotAllowed]);
            Error(operation, "413", [SchoolImportErrorCodes.FileLimit, ApiErrorCodes.RequestTooLarge]);
            Error(operation, "429", [ApiErrorCodes.RateLimited]);
            if (execute)
                Error(operation, "409", [SchoolImportErrorCodes.OperationConflict, SchoolOnboardingErrorCodes.Conflict]);
        }
        else if (route is "api/v1/academic/classes/{classId}/sessions" or "api/v1/academic/sessions/{sessionId}")
        {
            operation.Description += " محل فیزیکی اختیاری و فقط برای بینندگان مجاز جلسه است. در PATCH نبود فیلد مقدار قبلی را حفظ می‌کند. null صریح یا رشتهٔ خالی آن را پاک می‌کند.";
        }
    }
}
