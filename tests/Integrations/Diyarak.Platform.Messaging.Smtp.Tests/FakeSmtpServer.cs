using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Diyarak.Platform.Messaging.Smtp.Tests;

/// <summary>A mail server on this computer that speaks enough SMTP, keeps what it gets and refuses what it is told to.</summary>
internal sealed class FakeSmtpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _running;

    public FakeSmtpServer()
    {
        _listener.Start();
        _running = RunAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>Answers by command, e.g. RCPT: "550 5.1.1 no such mailbox".</summary>
    public Dictionary<string, string> Answers { get; } = [];

    /// <summary>Takes the connection and says nothing.</summary>
    public bool Silent { get; init; }

    /// <summary>Takes the message, and does not say so.</summary>
    public bool SilentAfterMessage { get; init; }

    /// <summary>TLS from the first byte, with a certificate that nobody vouches for.</summary>
    public bool SelfSigned { get; init; }

    public List<string> Commands { get; } = [];

    public List<string> Messages { get; } = [];

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _running;
        _listener.Stop();
        _stop.Dispose();
    }

    private async Task RunAsync()
    {
        while (true)
        {
            try
            {
                using TcpClient client = await _listener.AcceptTcpClientAsync(_stop.Token);
                await TalkAsync(client);
            }
            catch (IOException)
            {
                // The client went away.
            }
            catch (System.Security.Authentication.AuthenticationException)
            {
                // The client did not trust the certificate.
            }
            catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
            {
                return;
            }
        }
    }

    private async Task TalkAsync(TcpClient client)
    {
        Stream stream = client.GetStream();
        if (Silent)
        {
            await Task.Delay(Timeout.Infinite, _stop.Token);
            return;
        }

        if (SelfSigned)
        {
            using var key = RSA.Create(2048);
            using X509Certificate2 certificate = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                .CreateSelfSigned(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddYears(200));
            var secure = new SslStream(stream);
            stream = secure;
            await secure.AuthenticateAsServerAsync(certificate);
        }

        using var reader = new StreamReader(stream, Encoding.UTF8);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 mail.example.test ESMTP");

        while (await reader.ReadLineAsync(_stop.Token) is { } line)
        {
            Commands.Add(line);
            string command = line.Split(' ')[0].ToUpperInvariant();
            if (Answers.TryGetValue(command, out string? answer))
            {
                await writer.WriteLineAsync(answer);
                continue;
            }

            switch (command)
            {
                case "EHLO":
                    await writer.WriteLineAsync("250-mail.example.test\r\n250 AUTH PLAIN");
                    break;
                case "AUTH":
                    await writer.WriteLineAsync("235 ok");
                    break;
                case "DATA":
                    await writer.WriteLineAsync("354 go on");
                    Messages.Add(await ReadMessageAsync(reader));
                    if (SilentAfterMessage)
                        await Task.Delay(Timeout.Infinite, _stop.Token);
                    await writer.WriteLineAsync(Answers.GetValueOrDefault(".", "250 queued"));
                    break;
                case "QUIT":
                    await writer.WriteLineAsync("221 bye");
                    return;
                default:
                    await writer.WriteLineAsync("250 ok");
                    break;
            }
        }
    }

    private async Task<string> ReadMessageAsync(StreamReader reader)
    {
        var message = new StringBuilder();
        while (await reader.ReadLineAsync(_stop.Token) is { } line && line != ".")
            message.Append(line.StartsWith('.') ? line[1..] : line).Append("\r\n");

        return message.ToString();
    }
}
