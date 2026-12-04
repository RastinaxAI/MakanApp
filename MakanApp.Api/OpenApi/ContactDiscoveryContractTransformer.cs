using System.Text.Json.Nodes;
using MakanApp.Api.Errors;
using MakanApp.Application.Messaging;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace MakanApp.Api.OpenApi;

public sealed class ContactDiscoveryContractTransformer(MessagingOptions messagingOptions) : IOpenApiOperationTransformer, IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken ct)
    {
        var route = context.Description.RelativePath?.Split('?')[0];
        if (context.Description.HttpMethod == "GET" && route is "api/v1/contacts" or "api/v1/contacts/recent" or "api/v1/people/search")
        {
            foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>().Where(parameter => parameter.Name == "pageSize") ?? [])
            {
                parameter.MutableSchema().Maximum = messagingOptions.MaximumDirectoryPageSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
                parameter.MutableSchema().Default = JsonValue.Create(20);
            }
        }
        if (context.Description.HttpMethod == "POST" && route == "api/v1/conversations/direct")
        {
            operation.Summary = "شروع یا بازیابی Direct سراسریِ همان دو حساب";
            operation.Description = "نشست و حساب معتبر لازم است؛ نقش، مدرسه، سازمان، کلاس، رابطهٔ آموزشی، اشتراک، مخاطب ذخیره‌شده و آنلاین‌بودن گیرنده پیش‌شرط نیستند. Scope معتبر Personal یا Organization در این عملیات به Personal با OrganizationId=null هدایت می‌شود. رکورد سازمانی قدیمی تبدیل یا ادغام نمی‌شود و تاریخچه/ACL آن محفوظ است. زوج Personal یکتا و تکرار/رقابت درخواست‌ها همان گفتگو را برمی‌گرداند. Block هر دو جهت، Privacy انتخابی مخاطب، وضعیت حساب و Safety ارسال مستقل باقی می‌مانند.";
        }
        if (context.Description.HttpMethod != "POST" || route != "api/v1/people/resolve-batch") return Task.CompletedTask;
        operation.Summary = "تطبیق دقیق و سراسریِ Batch مخاطبین با رضایت همان حساب و دستگاه";
        operation.Description = "HTTPS و نشست معتبر لازم‌اند. ۱ تا ۱۰۰ مخاطب، هرکدام ۱ تا ۵ شماره و شناسهٔ محلی یکتا تا ۱۰۰ نویسه؛ بدنه حداکثر ۶۴ KiB و مجموعاً ۶ درخواست در دقیقه برای حساب در همهٔ دستگاه‌ها. فقط تطبیق خواندنی است؛ شماره، نام گوشی، حساب یا مخاطب جدید ذخیره نمی‌شود. شماره‌های نامعتبر یا بیش از ۸۰ نویسه در invalidPhoneCount شمرده می‌شوند. ناموجود، Block، Privacy محدود و حساب نامعتبر همگی matches=[] می‌دهند. نمایش شماره مجوز جدا دارد و شماره در DTO این پاسخ نیست. کشور خارجی حدس زده نمی‌شود. تغییر/لغو رضایت حین Query نتیجهٔ قدیمی را رد می‌کند. Retry اثر نوشتن ندارد ولی Rate Limit مصرف می‌کند. ذخیرهٔ انتخابی از API موجود Contacts یا دفترچهٔ خصوصی انجام شود.";
        operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        operation.Extensions["x-max-request-bytes"] = new JsonNodeExtension(JsonValue.Create(ContactDiscoveryBatch.MaximumRequestBodyBytes));
        operation.Extensions["x-account-requests-per-minute"] = new JsonNodeExtension(JsonValue.Create(ContactDiscoveryBatch.RequestsPerMinute));
        operation.Responses ??= new();
        Error(operation, "400", "Envelope نامعتبر؛ شمارهٔ نامعتبرِ داخل Envelope معتبر به‌تنهایی کل درخواست را رد نمی‌کند.", MessagingErrorCodes.PeopleResolveInvalid, ApiErrorCodes.InvalidRequest);
        Error(operation, "403", "رضایت جاری همان مالک/دستگاه لازم است؛ HTTP نیز مجاز نیست.", AddressBookErrorCodes.ConsentRequired, ApiErrorCodes.Forbidden);
        Error(operation, "413", "اندازهٔ بدنه بیش از ۶۴ KiB است.", ApiErrorCodes.RequestTooLarge);
        Error(operation, "429", "پنجرهٔ حساب پر است؛ Retry-After رعایت شود.", MessagingErrorCodes.DiscoveryRateLimited);
        operation.MutableResponse("429").Headers!["Retry-After"] = new OpenApiHeader { Description = "حداقل انتظار برحسب ثانیه", Schema = new OpenApiSchema { Type = JsonSchemaType.Integer, Minimum = "1" } };
        return Task.CompletedTask;
    }

    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken ct)
    {
        if (context.JsonTypeInfo.Type == typeof(ResolvePeopleBatchCommand) && schema.TryGetEditableProperty("contacts", out var contacts))
        { contacts.MinItems = 1; contacts.MaxItems = ContactDiscoveryBatch.MaximumContacts; contacts.Description = "شناسه‌های clientContactId در همان درخواست یکتا باشند؛ ترتیب پاسخ مانند ورودی است."; }
        if (context.JsonTypeInfo.Type == typeof(ContactDiscoveryItem))
        {
            if (schema.TryGetEditableProperty("clientContactId", out var id))
            { id.MinLength = 1; id.MaxLength = ContactDiscoveryBatch.MaximumClientContactIdLength; id.Description = "شناسهٔ محلی opaque و غیرخالی؛ نویسهٔ کنترلی مجاز نیست. نام مخاطب ارسال نشود."; }
            if (schema.TryGetEditableProperty("phoneNumbers", out var phones))
            { phones.MinItems = 1; phones.MaxItems = ContactDiscoveryBatch.MaximumPhonesPerContact; phones.Description = "شمارهٔ دقیق؛ Canonical مرکزی، ارقام فارسی/عربی و جداکننده‌ها. شمارهٔ نامعتبر، null یا بیش از ۸۰ نویسه جزو invalidPhoneCount است؛ در نتیجه چاپ نمی‌شود."; }
        }
        return Task.CompletedTask;
    }

    private static void Error(OpenApiOperation operation, string status, string description, params string[] codes)
    {
        var values = new JsonArray(); foreach (var code in codes) values.Add(JsonValue.Create(code));
        operation.Responses![status] = new OpenApiResponse
        {
            Description = description,
            Content = new Dictionary<string, OpenApiMediaType> { ["application/problem+json"] = new() { Schema = ApiContractDocumentTransformer.ProblemReference() } },
            Extensions = new Dictionary<string, IOpenApiExtension> { ["x-error-codes"] = new JsonNodeExtension(values) }
        };
    }
}
