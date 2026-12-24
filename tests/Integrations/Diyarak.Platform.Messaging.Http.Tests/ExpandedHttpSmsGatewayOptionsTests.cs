using Xunit;

namespace Diyarak.Platform.Messaging.Http.Tests;

public sealed class ExpandedHttpSmsGatewayOptionsTests
{
    [Fact]
    public void Valid_options_pass_validation()
    {
        Valid().Validate(allowInsecureHttp: false);
    }

    [Fact]
    public void SectionName_constant()
    {
        Assert.Equal("Messaging:Sms:Http", HttpSmsGatewayOptions.SectionName);
    }

    [Fact]
    public void Validation_names_the_section_it_is_given()
    {
        HttpSmsGatewayOptions options = new()
        {
            Endpoint = new Uri("http://backup-sms.example.test/send"),
            Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
        };

        InvalidOperationException fallback = Assert.Throws<InvalidOperationException>(
            () => options.Validate(allowInsecureHttp: false, "Messaging:Sms:HttpFallback"));
        Assert.Equal("Messaging:Sms:HttpFallback:Endpoint must use HTTPS.", fallback.Message);

        InvalidOperationException primary = Assert.Throws<InvalidOperationException>(() => options.Validate(allowInsecureHttp: false));
        Assert.Equal("Messaging:Sms:Http:Endpoint must use HTTPS.", primary.Message);
    }

    [Fact]
    public void Text_support_follows_the_message_placeholder()
    {
        Assert.True(Valid().SupportsText);
        Assert.False(new HttpSmsGatewayOptions { Parameters = new() { ["to"] = "{phone}", ["otp"] = "{code}" } }.SupportsText);
    }

    [Fact]
    public void DefaultMessageTemplate_contains_code_placeholder()
    {
        Assert.Contains("{code}", HttpSmsGatewayOptions.DefaultMessageTemplate);
    }

    [Fact]
    public void Null_endpoint_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = null,
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
            }.Validate(false));
    }

    [Fact]
    public void Relative_endpoint_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("/send", UriKind.Relative),
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
            }.Validate(false));
    }

    [Fact]
    public void Http_endpoint_throws_without_allow()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("http://sms.example.com/send"),
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
            }.Validate(allowInsecureHttp: false));
    }

    [Fact]
    public void Http_endpoint_allowed_with_flag()
    {
        new HttpSmsGatewayOptions
        {
            Endpoint = new Uri("http://sms.example.com/send"),
            Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
            MessageTemplate = "Code: {code}",
        }.Validate(allowInsecureHttp: true);
    }

    [Fact]
    public void Invalid_method_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Method = "PUT",
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
            }.Validate(false));
    }

    [Fact]
    public void Get_method_accepted()
    {
        new HttpSmsGatewayOptions
        {
            Endpoint = new Uri("https://sms.example.com/send"),
            Method = "GET",
            Encoding = HttpSmsGatewayEncoding.Query,
            Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
            MessageTemplate = "Code: {code}",
        }.Validate(false);
    }

    [Fact]
    public void Get_with_json_encoding_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Method = "GET",
                Encoding = HttpSmsGatewayEncoding.Json,
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
            }.Validate(false));
    }

    [Fact]
    public void Undefined_encoding_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Encoding = (HttpSmsGatewayEncoding)99,
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
            }.Validate(false));
    }

    [Fact]
    public void Empty_parameters_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Parameters = [],
                MessageTemplate = "Code: {code}",
            }.Validate(false));
    }

    [Fact]
    public void Parameters_without_phone_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Parameters = new() { ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
            }.Validate(false));
    }

    [Fact]
    public void Parameters_without_message_or_code_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Parameters = new() { ["to"] = "{phone}" },
                MessageTemplate = "Code: {code}",
            }.Validate(false));
    }

    [Fact]
    public void Parameters_with_code_placeholder_accepted()
    {
        new HttpSmsGatewayOptions
        {
            Endpoint = new Uri("https://sms.example.com/send"),
            Parameters = new() { ["to"] = "{phone}", ["otp"] = "{code}" },
            MessageTemplate = "Code: {code}",
        }.Validate(false);
    }

    [Fact]
    public void MessageTemplate_without_code_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "No placeholder here",
            }.Validate(false));
    }

    [Fact]
    public void ApiKey_referenced_but_empty_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}", ["key"] = "{apiKey}" },
                MessageTemplate = "Code: {code}",
                ApiKey = "",
            }.Validate(false));
    }

    [Fact]
    public void ApiKey_referenced_and_set_passes()
    {
        new HttpSmsGatewayOptions
        {
            Endpoint = new Uri("https://sms.example.com/send"),
            Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}", ["key"] = "{apiKey}" },
            MessageTemplate = "Code: {code}",
            ApiKey = "secret123",
        }.Validate(false);
    }

    [Fact]
    public void BasicAuth_requires_api_key()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
                BasicAuthUsername = "user",
                ApiKey = "",
            }.Validate(false));
    }

    [Fact]
    public void BasicAuth_rejects_colon_in_username()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
                BasicAuthUsername = "user:name",
                ApiKey = "key",
            }.Validate(false));
    }

    [Fact]
    public void BasicAuth_conflicts_with_auth_header()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
                BasicAuthUsername = "user",
                ApiKey = "key",
                Headers = new() { ["Authorization"] = "Bearer token" },
            }.Validate(false));
    }

    [Fact]
    public void Invalid_header_name_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
                Headers = new() { [""] = "value" },
            }.Validate(false));
    }

    [Fact]
    public void Header_value_with_newline_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
                Headers = new() { ["X-Custom"] = "line1\nline2" },
            }.Validate(false));
    }

    [Fact]
    public void Timeout_zero_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
                TimeoutSeconds = 0,
            }.Validate(false));
    }

    [Fact]
    public void Timeout_61_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new HttpSmsGatewayOptions
            {
                Endpoint = new Uri("https://sms.example.com/send"),
                Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
                MessageTemplate = "Code: {code}",
                TimeoutSeconds = 61,
            }.Validate(false));
    }

    [Fact]
    public void Timeout_1_accepted()
    {
        new HttpSmsGatewayOptions
        {
            Endpoint = new Uri("https://sms.example.com/send"),
            Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
            MessageTemplate = "Code: {code}",
            TimeoutSeconds = 1,
        }.Validate(false);
    }

    [Fact]
    public void Timeout_60_accepted()
    {
        new HttpSmsGatewayOptions
        {
            Endpoint = new Uri("https://sms.example.com/send"),
            Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
            MessageTemplate = "Code: {code}",
            TimeoutSeconds = 60,
        }.Validate(false);
    }

    [Theory]
    [InlineData(HttpSmsGatewayEncoding.Query, 1)]
    [InlineData(HttpSmsGatewayEncoding.Form, 2)]
    [InlineData(HttpSmsGatewayEncoding.Json, 3)]
    public void Encoding_enum_values(HttpSmsGatewayEncoding encoding, int expected)
    {
        Assert.Equal(expected, (int)encoding);
    }

    [Fact]
    public void Encoding_has_exactly_3_members()
    {
        Assert.Equal(3, Enum.GetValues<HttpSmsGatewayEncoding>().Length);
    }

    [Fact]
    public void Defaults_are_sensible()
    {
        var opts = new HttpSmsGatewayOptions();
        Assert.Equal("POST", opts.Method);
        Assert.Equal(HttpSmsGatewayEncoding.Json, opts.Encoding);
        Assert.Equal(10, opts.TimeoutSeconds);
        Assert.Equal(string.Empty, opts.ApiKey);
        Assert.Null(opts.BasicAuthUsername);
        Assert.Null(opts.SuccessBodyContains);
    }

    [Fact]
    public void PhoneDigits_placeholder_satisfies_phone_check()
    {
        new HttpSmsGatewayOptions
        {
            Endpoint = new Uri("https://sms.example.com/send"),
            Parameters = new() { ["to"] = "{phoneDigits}", ["body"] = "{message}" },
            MessageTemplate = "Code: {code}",
        }.Validate(false);
    }

    [Fact]
    public void PhoneLocal_placeholder_satisfies_phone_check()
    {
        new HttpSmsGatewayOptions
        {
            Endpoint = new Uri("https://sms.example.com/send"),
            Parameters = new() { ["to"] = "{phoneLocal}", ["body"] = "{message}" },
            MessageTemplate = "Code: {code}",
        }.Validate(false);
    }

    private static HttpSmsGatewayOptions Valid() => new()
    {
        Endpoint = new Uri("https://sms.example.com/send"),
        Method = "POST",
        Encoding = HttpSmsGatewayEncoding.Json,
        Parameters = new() { ["to"] = "{phone}", ["body"] = "{message}" },
        MessageTemplate = "Code: {code}",
    };
}
