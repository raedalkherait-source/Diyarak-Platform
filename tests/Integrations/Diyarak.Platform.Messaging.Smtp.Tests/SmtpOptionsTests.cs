using Xunit;

namespace Diyarak.Platform.Messaging.Smtp.Tests;

public sealed class SmtpOptionsTests
{
    [Fact]
    public void Complete_settings_are_taken_with_the_usual_port_and_security()
    {
        SmtpOptions options = Valid();
        options.Validate(allowInsecure: false);
        Assert.Equal((587, SmtpSecurity.StartTls, "ديارك"), (options.Port, options.Security, options.FromName));
    }

    [Theory]
    [InlineData("", 587, SmtpSecurity.StartTls, "me", "pw", "a@b.test", 20, "Host")]
    [InlineData("https://mail.test", 587, SmtpSecurity.StartTls, "me", "pw", "a@b.test", 20, "Host")]
    [InlineData("mail.test", 0, SmtpSecurity.StartTls, "me", "pw", "a@b.test", 20, "Port")]
    [InlineData("mail.test", 587, SmtpSecurity.None, "me", "pw", "a@b.test", 20, "Security")]
    [InlineData("mail.test", 587, (SmtpSecurity)9, "me", "pw", "a@b.test", 20, "Security")]
    [InlineData("mail.test", 587, SmtpSecurity.StartTls, "", "", "a@b.test", 20, "Username")]
    [InlineData("mail.test", 587, SmtpSecurity.StartTls, "me", "", "a@b.test", 20, "Password")]
    [InlineData("mail.test", 587, SmtpSecurity.StartTls, "me", "pw", "diyarak", 20, "From")]
    [InlineData("mail.test", 587, SmtpSecurity.StartTls, "me", "pw", "a@b.test", 0, "TimeoutSeconds")]
    public void A_missing_or_wrong_setting_is_named(
        string host, int port, SmtpSecurity security, string username, string password, string from, int timeout, string named)
    {
        var options = new SmtpOptions
        {
            Host = host,
            Port = port,
            Security = security,
            Username = username,
            Password = password,
            From = from,
            TimeoutSeconds = timeout,
        };

        Assert.Contains(named, Assert.Throws<InvalidOperationException>(() => options.Validate(allowInsecure: false)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_development_may_do_without_tls_and_a_password() =>
        new SmtpOptions { Host = "localhost", Port = 1025, Security = SmtpSecurity.None, From = "a@b.test" }.Validate(allowInsecure: true);

    private static SmtpOptions Valid() => new() { Host = "mail.test", Username = "me", Password = "pw", From = "a@b.test" };
}
