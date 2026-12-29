using System.Diagnostics;
using System.Text;
using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Messaging.Http;

namespace Diyarak.Api.Messaging;

/// <summary>
/// Sends one message through every configured provider, and tells the owner in their language what each answered and what
/// may be wrong (ADR-0266). Without messages nobody can sign in, not even to read what is wrong.
/// </summary>
internal static class SmsTrial
{
    internal const string Command = "test-sms";
    internal const string Code = "000000";
    private const int ShownCharacters = 600;

    /// <summary>Without the rest of the API, which would start its workers and need the database.</summary>
    internal static async Task<int> RunAsync(string? phone, IConfiguration configuration, TextWriter output)
    {
        await using ServiceProvider services = new ServiceCollection().AddHttpClient().BuildServiceProvider();
        using HttpClient client = services.GetRequiredService<IHttpClientFactory>().CreateClient();
        return await RunAsync(phone, configuration, client, output);
    }

    /// <summary>Returns 0 when every provider took the message.</summary>
    internal static async Task<int> RunAsync(string? phone, IConfiguration configuration, HttpClient client, TextWriter output)
    {
        phone = string.IsNullOrWhiteSpace(phone) ? configuration["Moderation:ModeratorPhoneNumbers:0"] : phone.Trim();
        if (phone is ['0', '9', ..])
            phone = $"+963{phone[1..]}";

        if (!PhoneNumber.TryCreate(phone, out PhoneNumber? number))
        {
            await output.WriteLineAsync("✗ اكتب رقم هاتفك مع رمز البلد: bash deploy/test-sms.sh +9639XXXXXXXX");
            return 1;
        }

        List<string> sections = [HttpSmsGatewayOptions.SectionName];
        if (configuration.GetSection(SmsGatewayServiceCollectionExtensions.FallbackSectionName).Exists())
            sections.Add(SmsGatewayServiceCollectionExtensions.FallbackSectionName);

        bool allSent = true;
        foreach (string section in sections)
        {
            string name = section.Replace(":", "__", StringComparison.Ordinal);
            await output.WriteLineAsync($"المزوّد {name}: أرسل رمزاً وهمياً ({Code}) إلى {number.Value}…");
            allSent &= await TryProviderAsync(section, name, number, configuration, client, output);
        }

        return allSent ? 0 : 1;
    }

    private static async Task<bool> TryProviderAsync(
        string section,
        string name,
        PhoneNumber number,
        IConfiguration configuration,
        HttpClient client,
        TextWriter output)
    {
        HttpSmsGatewayOptions options;
        try
        {
            options = SmsGatewayServiceCollectionExtensions.Load(configuration, section, allowInsecureHttp: false).Options;
        }
        catch (InvalidOperationException exception)
        {
            await output.WriteLineAsync($"✗ إعداد ناقص أو خاطئ في deploy/api.env، ولم تُرسل رسالة: {exception.Message}");
            return false;
        }

        long start = Stopwatch.GetTimestamp();
        SmsGatewayAnswer answer;
        try
        {
            answer = await new HttpSmsGatewayOtpSender(client, options).TryAsync(number, Code);
        }
        catch (Exception exception) when (exception is OtpDeliveryException or OperationCanceledException or HttpRequestException)
        {
            await output.WriteLineAsync($"✗ {WhyNoAnswer(exception, options.Endpoint!.Host, name)}");
            return false;
        }

        await output.WriteLineAsync($"أجاب بالرمز {answer.StatusCode} خلال {Stopwatch.GetElapsedTime(start).TotalSeconds:0.0} ثانية. نص الجواب:");
        await output.WriteLineAsync($"    {Shown(answer.Body, options)}");

        if (answer.StatusCode is < 200 or > 299)
        {
            await output.WriteLineAsync($"✗ رفض المزوّد الرسالة. {WhyRefused(answer.StatusCode, name)}");
            return false;
        }

        if (!answer.Confirmed)
        {
            await output.WriteLineAsync(
                $"✗ ليس في الجواب النص «{options.SuccessBodyContains}» المكتوب في {name}__SuccessBodyContains، فيعدّ الموقع الرسالة فاشلة. " +
                "إن وصلتك الرسالة فصحّح هذا النص، وإلا فالجواب أعلاه يقول السبب.");
            return false;
        }

        await output.WriteLineAsync("✓ قبل المزوّد الرسالة. تأكد الآن أنها وصلت إلى الهاتف، وأن نصها العربي سليم.");
        await output.WriteLineAsync(string.IsNullOrEmpty(options.SuccessBodyContains)
            ? $"  إن لم تصل خلال دقائق فاقرأ الجواب أعلاه. إن كان يصف خطأً فاكتب في {name}__SuccessBodyContains نصاً يظهر في جواب النجاح وحده. وإلا فاسأل المزوّد عن هذه الرسالة."
            : "  إن لم تصل خلال دقائق فاسأل المزوّد عن هذه الرسالة.");
        return true;
    }

    private static string WhyNoAnswer(Exception exception, string host, string name) =>
        (exception.InnerException ?? exception) switch
        {
            HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError } =>
                $"لا يوجد خادم بالاسم {host}. راجع {name}__Endpoint في deploy/api.env.",
            HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError } =>
                $"تعذّر اتصال آمن مع {host}. راجع العنوان، أو اسأل المزوّد عن شهادة خادمه.",
            HttpRequestException => $"تعذّر الاتصال مع {host}. قد يمنع المزوّد عنوان خادمك، فاطلب منه السماح له.",
            OperationCanceledException => $"لم يجب {host} في الوقت المحدد. أعد المحاولة. إن تكرر ذلك فقد يمنع المزوّد عنوان خادمك.",
            _ => $"إعداد خاطئ في {name}__Headers: قيمة فيها سطر جديد.",
        };

    private static string WhyRefused(int status, string name) => status switch
    {
        401 or 403 => $"الأرجح أن المفتاح خاطئ، أو أن المزوّد لا يسمح لعنوان خادمك. راجع {name}__ApiKey.",
        402 => "الأرجح أن رصيدك عنده انتهى.",
        404 or 405 => $"الأرجح أن العنوان أو الطريقة خاطئان. راجع {name}__Endpoint و{name}__Method.",
        429 => "أرسلت إليه كثيراً في وقت قصير. انتظر ثم أعد.",
        >= 300 and < 400 => $"العنوان ينقل إلى عنوان آخر. اكتب العنوان الأخير في {name}__Endpoint.",
        >= 500 => "الخلل عنده. أعد بعد قليل، ثم اسأله.",
        _ => $"الأرجح أن اسم حقل أو شكل الرقم خاطئ. قارن {name}__Parameters__* بتوثيق المزوّد.",
    };

    /// <summary>One line without the credential, which some providers repeat, and without codes that steer a terminal.</summary>
    private static string Shown(string body, HttpSmsGatewayOptions options)
    {
        foreach (string? secret in new[] { options.ApiKey, options.BasicAuthUsername })
        {
            if (string.IsNullOrWhiteSpace(secret))
                continue;

            body = body
                .Replace(secret, "***", StringComparison.OrdinalIgnoreCase)
                .Replace(Uri.EscapeDataString(secret), "***", StringComparison.OrdinalIgnoreCase);
        }

        var line = new StringBuilder(body.Length);
        foreach (string word in body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            line.Append(line.Length > 0 ? " " : "").Append(string.Concat(word.Where(character => !char.IsControl(character))));

        if (line.Length == 0)
            return "(فارغ)";

        return line.Length > ShownCharacters ? $"{line.ToString(0, ShownCharacters)}…" : line.ToString();
    }
}
