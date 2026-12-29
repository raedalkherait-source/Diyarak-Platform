namespace Diyarak.Platform.Messaging.Http;

/// <summary>
/// What an SMS provider answered. The body can hold the number, the code and the credential. It is confirmed when the
/// platform would count the message as sent.
/// </summary>
public sealed record SmsGatewayAnswer(int StatusCode, string Body, bool Confirmed);
