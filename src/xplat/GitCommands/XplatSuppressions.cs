// CA1416 findings in upstream sources that cannot run on Linux or macOS, suppressed per member so that the rule still fails
// the build for any other Windows-only call. Only the cross-platform build sees CA1416: upstream targets net10.0-windows.

using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage(
    "Interoperability",
    "CA1416:Validate platform compatibility",
    Scope = "member",
    Target = "~M:GitCommands.GitModule.IsRunningGitProcess~System.Boolean",
    Justification = "TryGetCommandLine is called in a lambda inside an OperatingSystem.IsWindows() block; the analyzer does not carry the guard into lambdas.")]
