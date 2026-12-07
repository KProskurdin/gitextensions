// CA1416 findings in upstream tests that never run on Linux or macOS, suppressed per type so that the rule still fails the
// build for any other Windows-only call. Only the cross-platform build sees CA1416: upstream targets net10.0-windows.

using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage(
    "Interoperability",
    "CA1416:Validate platform compatibility",
    Scope = "type",
    Target = "~T:GitCommandsTests.Git.Extensions.ProcessExtensionsTests",
    Justification = "The fixture is [Platform(Include = \"Win\")], so NUnit runs it on Windows only; the analyzer does not read NUnit attributes.")]
