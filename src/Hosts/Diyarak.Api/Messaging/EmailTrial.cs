using System.Text;
using Diyarak.Platform.Messaging.Smtp;

namespace Diyarak.Api.Messaging;

/// <summary>
/// Sends one message through the configured mail server, and tells the owner in their language what may be wrong
/// (ADR-0266, ADR-0290). Without messages nobody can sign in, not even to read what is wrong.
/// </summary>
internal static class EmailTrial
{
    internal const string Command = "test-email";
    internal const string Code = "000000";
    private const string Section = "Messaging__Email";
    private const int ShownCharacters = 600;

    /// <summary>Without the rest of the API, which would start its workers and need the database. Returns 0 when the server took the message.</summary>
    internal static async Task<int> RunAsync(string? address, IConfiguration configuration, TextWriter output, bool allowInsecure = false)
    {
        address = string.IsNullOrWhiteSpace(address) ? configuration["Moderation:ModeratorEmails:0"] : address;
        if (!EmailAddress.TryCreate(address, out EmailAddress? email))
        {
            await output.WriteLineAsync("✗ اكتب بريدك الإلكتروني: bash deploy/test-email.sh name@example.com");
            return 1;
        }

        SmtpOptions options;
        try
        {
            options = EmailSenderServiceCollectionExtensions.Load(configuration, allowInsecure);
        }
        catch (InvalidOperationException exception)
        {
            await output.WriteLineAsync($"✗ إعداد ناقص أو خاطئ في deploy/api.env، ولم تُرسل رسالة: {exception.Message}");
            return 1;
        }

        await output.WriteLineAsync($"أرسل رمزاً وهمياً ({Code}) من {options.From} إلى {email.Value} عبر {options.Host}:{options.Port}…");
        SmtpOutcome outcome = await new SmtpEmailSender(options).TryAsync(email, SmtpEmailSender.CodeMessage(Code));
        if (outcome.Failure is not { } failure)
        {
            await output.WriteLineAsync("✓ قبل خادم البريد الرسالة. تأكد الآن أنها وصلت، وأنها في الوارد لا في البريد غير المرغوب فيه.");
            await output.WriteLineAsync("  إن وصلت إلى غير المرغوب فيه أو لم تصل، فراجع سجلي SPF وDKIM لنطاقك عند مزوّد البريد، ثم جرّب بريداً من مزوّد آخر.");
            return 0;
        }

        if (outcome.Answer is { } answer)
        {
            await output.WriteLineAsync("أجاب خادم البريد:");
            await output.WriteLineAsync($"    {Shown(answer, options)}");
        }

        await output.WriteLineAsync($"✗ {Why(failure, options)}");
        return 1;
    }

    private static string Why(SmtpFailure failure, SmtpOptions options) => failure switch
    {
        SmtpFailure.HostNotFound => $"لا يوجد خادم بالاسم {options.Host}. راجع {Section}__Host في deploy/api.env.",
        SmtpFailure.NoConnection => $"تعذّر الاتصال مع {options.Host} على المنفذ {options.Port}. راجع {Section}__Port، واسأل مستضيف خادمك إن كان يمنع هذا المنفذ.",
        SmtpFailure.NotSecure => $"تعذّر اتصال آمن مع {options.Host}. المنفذ 587 يحتاج {Section}__Security=StartTls، والمنفذ 465 يحتاج Tls.",
        SmtpFailure.SignInRefused => $"رفض الخادم اسم المستخدم أو كلمة المرور. راجع {Section}__Username (وهو غالباً البريد كاملاً) و{Section}__Password.",
        SmtpFailure.SenderRefused => $"رفض الخادم المرسِل. يجب أن يكون {Section}__From بريداً يسمح به هذا الحساب، وهو غالباً بريده نفسه.",
        SmtpFailure.RecipientRefused => "رفض الخادم بريد المستلم. تأكد من كتابته، أو جرّب غيره.",
        SmtpFailure.MessageRefused => "رفض الخادم الرسالة، والسبب في جوابه. قد يكون الحساب جديداً أو بلغ حدّ الإرسال.",
        SmtpFailure.TimedOut => $"لم يجب {options.Host} في الوقت المحدد. أعد المحاولة. إن تكرر ذلك فقد يمنع مستضيف خادمك المنفذ {options.Port}، فاسأله.",
        _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, null),
    };

    /// <summary>One line without the credential and without codes that steer a terminal.</summary>
    private static string Shown(string answer, SmtpOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.Password))
            answer = answer.Replace(options.Password, "***", StringComparison.Ordinal);

        var line = new StringBuilder(answer.Length);
        foreach (string word in answer.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            line.Append(line.Length > 0 ? " " : "").Append(string.Concat(word.Where(character => !char.IsControl(character))));

        return line.Length > ShownCharacters ? $"{line.ToString(0, ShownCharacters)}…" : line.ToString();
    }
}
