// The cross-platform app sets ThreadHelper.JoinableTaskContext at startup, as the WinForms app does. That setter is
// internal upstream, so the shadow GitExtUtils grants friend access to the app here instead of editing upstream. The
// tests of commands that go into the command log set it too.

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("GitExtensions")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("GitExtensions.Xplat.Core.Tests")]
