using System.Diagnostics;

namespace Diyarak.Api;

internal static class Diagnostics
{
    internal const string ServiceName = "Diyarak.Api";

    internal static readonly ActivitySource ActivitySource = new(ServiceName);
}
