# Git Extensions XK: implementation plan

**Git Extensions XK** is the name of this fork's app since 2026-12-31. It is a separate app that installs and runs beside Git
Extensions (section 9, question 18).

Status: cleaned up 2026-11-22. Completed milestones and plans were removed, and decided questions reduced to their outcome;
their full text is in git history (this file and `UI-PARITY.md` before 2026-11-22). Owner: KProskurdin. Working branch:
`feature/cross-os-ui`.

Goals this plan serves (both are hard requirements):
1. **A cross-platform application**, not only passing tests: Git Extensions runs as a usable app on
   Windows, Linux and macOS.
2. **Cheap upstream merges for the life of the fork**, including the case where the fork is never
   merged upstream (section 11).

## 1. Goal

Make Git Extensions run on Windows, Linux and macOS, while the fork keeps merging upstream
(`gitextensions/gitextensions`) without permanent conflicts.

## 2. Where we are

| Area | State | Evidence |
|---|---|---|
| Shared core (`GitCommands`, `GitExtUtils`, `ResourceManager`, `GitExtensions.Extensibility`, `GitUIPluginInterfaces`) as `net10.0` | Done | `src/xk/*` shadow projects. Every non-UI upstream test project has a shadow in `GitExtensions.xk.slnx` (section 8). On the tree merged with upstream `9a3b270c9`, all 12 projects pass on Windows (2026-12-31: 3100 pass, 3 ignored with reasons) and Linux (WSL, the same day: 2911 pass, 237 ignored with reasons); macOS not run yet. On the tree merged with `31a52ca31`, all 12 pass on macOS (2026-12-20: 2889 pass, 237 ignored with reasons). On the tree merged with `2d895ad4e`, all 12 pass on every OS. Windows 2026-12-03: 4153 pass, 3 ignored with reasons (`GitCommands.Tests` 3583 and 2). Linux (WSL) 2026-12-03 and macOS 2026-11-29: 3965 pass, 226 ignored with reasons (`GitCommands.Tests` 3442 and 174) |
| Avalonia app | M1 to M6 done; UI parity with the WinForms app done up to `9a3b270c9` | `src/xk/GitExtensions.XK.App`. `PORTING-MAP.md`: every row `ported`, `windows-only` or skipped with a reason; all decided up to `9a3b270c9`. On the tree merged with it: Windows 2026-12-31, core 1904 and app 1048; Linux (WSL) the same day, core 1913 and app 1045, all passing. On the tree merged with `31a52ca31`: macOS 2026-12-20, core 1858 and app 1016, all passing. Up to `2d895ad4e` (decided in full on 2026-11-29, after `port-drift.sh` was found to have checked only each row's first file; `SYNC-LOG.md`). On the tree merged with `2d895ad4e`, all passing: macOS 2026-11-29, core 1553 and app 899; Windows 2026-12-03 (with the fixes of 2026-12-01), core 1565 and app 910; Linux (WSL) 2026-12-03, core 1571 and app 907 |
| Upstream files | Clean but for the files in section 5 | The 13 upstream workflows are back to upstream's content; `.gitignore` (one line), `README.md` (a note at the top) and `CLAUDE.md` (fork file) are the changes at upstream paths |
| Seams | 10 | Section 5 |
| Fork workflow | Set up but for CI | `master` mirrors `upstream/master` (moved by the user); `9a3b270c9` merged into `feature/cross-os-ui` on 2026-12-31 (`4caa48940`), the fork base in `SYNC-LOG.md`; `port-drift.sh` (checking every file of a row since 2026-11-29, and its designer file since 2026-12-31) and `xk-drift.sh` report nothing open against upstream `master`, which is the fork base |
| CI | **Off on purpose** since 2026-11-08 | `.github/workflows/xk.yml` is commented out until the user sets CI up by hand (question 16, decided 2026-11-24). Windows and macOS are checked by local runs, Linux by WSL on the Windows machine (question 12; last run 2026-12-31) |

The shared core is portable. The UI is where upstream changes most often, which is why the plan keeps the WinForms UI
untouched and builds a second UI beside it.

## 3. Principles

0. **Mergeable for the whole life of the fork.** Upstream merges are a routine that must stay
   cheap, not only while cross-platform work is active. The fork may never be accepted upstream,
   and it may outlive the people who started it, so every decision is checked against the
   question "can someone who did not write this still merge upstream into it in an afternoon?"
   Section 11 defines the rules and the measures.
1. **Additive fork.** Never edit an upstream file to make the fork work. New code lives under
   `src/xk`, `tests/xk`, `docs/xk` and `GitExtensions.xk.slnx`. Exceptions are
   listed as seams (section 5).
2. **One engine, two shells.** The git engine stays shared and is used as-is. The WinForms shell and
   the Avalonia shell both call it. Logic that is currently inside WinForms forms is
   **reimplemented** in the new shell, never moved out of the upstream form: moving it would edit an
   upstream file. Each reimplementation is traceable (section 6), and upstream changes to the
   original are tracked, so the copy is not silently left behind.
3. **Platform differences are explicit.** Each Windows-only expectation is marked as ignored with
   a reason (`XKPlatformSkips.cs`), and the Linux expectation is written as its own test
   (`XKLinux*.cs`). Nothing is silently excluded.
4. **No commits from automation.** The user commits. Work stays in the working tree until then.
5. **Measure before porting.** Each milestone has an exit criterion that can be checked by a
   build, a test, or a screenshot.
6. **MVVM for new and reworked UI** (decided 2026-11-13, the user). A new window, dialog, user
   control or panel keeps its state and commands in a view model in `GitExtensions.XK.Core`,
   without Avalonia types, and its view binds to it (compiled bindings, `x:DataType`, commands
   with `CanExecute`). An existing one that is reworked (new behavior, a layout change, or its
   logic rewritten; not a small fix) moves to MVVM in the same change. Code-behind keeps only view
   concerns. View models are tested with plain NUnit tests. They use CommunityToolkit.Mvvm
   (`ObservableObject`, `[ObservableProperty]`, `[RelayCommand]`; section 9, question 17), and no
   other MVVM library. Button and menu actions are commands, and menus built in code are entries a
   view model lists (decided 2026-11-17). The pattern and its gotchas are `MVVM.md`.

## 4. Repository layout

```
src/
  app/                      upstream, untouched
  plugins/                  upstream, untouched
  xk/
    Directory.Build.props   common settings for all shadow and new projects
    Directory.Packages.props central package versions for xk
    eng/                    SharedSources.targets, XKPatch.targets, SupportedOSPlatforms.cs, XKFriends.cs, Generate-KeysShim.ps1,
                            publish-app.sh (the packages, M7), Installer.wxs (the Windows .msi)
    WinFormsShim/           stand-in WinForms types with host hooks
    GitCommands/ ...        shadow projects (same names as upstream, sources linked)
    GitExtensions.XK.App/   Avalonia app
    GitExtensions.XK.Core/  UI-agnostic services and view models
    plugins/                upstream's plugins built for the new shell
tests/
  app/                      upstream, untouched
  xk/
    CommonTestUtils/        shadow of upstream test helpers, plus TestAppSettingsAttribute replacement and
                            XKSkipOnNonWindowsAttributeBase (the skip list base of every other shadow test project)
    GitCommands.Tests/      shadow of upstream tests, XKPlatformSkips.cs, XKLinux*.cs
    GitExtensions.Extensibility.Tests/, GitExtUtils.Tests/, ResourceManager.Tests/
                            shadows of the other non-UI upstream unit tests, each with its XKPlatformSkips.cs
    plugins/                shadows of the non-UI plugin unit tests (DeleteUnusedBranches, GitUIPluginInterfaces,
                            ReleaseNotesGenerator, BuildServerIntegration/*). Not shadowed, because they test WinForms
                            forms: FindLargeFiles.Tests, BugReporter.Tests, GitUI.Tests and the integration tests
    GitExtensions.XK.Core.Tests/  view model and service tests
    GitExtensions.XK.App.Tests/   Avalonia headless tests
tests/xk/
  XKTestUserData.cs     moves the settings folder of every test assembly, so tests never touch the user's settings
  run-tests.sh             builds and tests every shadow test project (Windows via cmd.exe; Linux/macOS directly)
  run-with-watchdog.sh     CI: runs the app with a time limit and reports its processes and stacks if it hangs
  ci-report.py             CI: turns each suite's .trx into job annotations, readable without a sign-in
  make-bench-repo.sh       builds the 5500-commit repository of the revision graph benchmark
  reference-pictures.ps1   takes docs/xk/reference/windows from upstream's WinForms app (Windows)
  verify-upstream.sh       runs the same against upstream/master in a temporary worktree
  port-drift.sh            lists upstream commits that touched ported files since the recorded commit (every file a row names)
  xk-drift.sh           flags mirrored upstream test classes (from each XKLinux* file's "// Mirrors:" line and
                           the XKPlatformSkips.cs entries) that changed or disappeared, in every shadow test project
docs/xk/
  PLAN.md                  this file
  SYNC-LOG.md              one row per upstream check or merge, and the items still open from a merge
  PORTING-MAP.md           one row per ported upstream file
  MVVM.md                  the MVVM pattern of the app, its gotchas and the pieces to reuse
  MACOS.md                 setup, commands and the open checks for working on a Mac
  reference/windows/       pictures of the WinForms app, which cannot run on a Mac (question 14; tests/xk/reference-pictures.ps1)
GitExtensions.xk.slnx    solution for everything above
.github/workflows/xk.yml CI: shadow tests on Windows, Linux and macOS, nightly upstream check (off, question 16)
```

## 5. Seams: the complete list

A seam is an upstream line that must change for the shared core to run cross-platform. Seams are
applied at build time by `XKPatch` (the build fails if an upstream merge moves the anchor), or
by an additive file.

| # | Where | Change | Why | Upstream fix candidate |
|---|---|---|---|---|
| S1 | `AppSettings.cs` | Registry key replaced by `XKRegistryKey` (real registry on Windows, `EmulatedRegistryStore` JSON file elsewhere) | Settings are read from the registry in the static constructor | Yes, a cross-platform settings store would be an upstream discussion |
| S2 | `AppSettings.SaveSettings` | Named mutex name avoids `/` on non-Windows | `/` makes `Mutex` throw, upstream swallows the error, so settings were never saved | Yes, real bug on Linux |
| S3 | `DebugHelpers.cs` | `IsTestRunning` also detects NUnit | Only `testhost.exe` was recognized | Yes, real bug on Linux |
| S4 | `PathEqualityComparer.cs` | Trims `Path.DirectorySeparatorChar` instead of `'\'` | `/repo/` and `/repo` compared unequal on Linux | Yes, real bug on Linux |
| S5 | `GitExtUtils`, `GitCommands` | `InternalsVisibleTo("GitExtensionsXK")` in `eng/XKFriends.cs` and `GitCommands/XKFriends.cs` | The setter of `ThreadHelper.JoinableTaskContext` and `AppSettings.SetDocumentationBaseUrl` are internal, and upstream's own grants name `GitExtensions` | Maybe, a public initializer would be cleaner |
| S6 | `CommonAssemblyInfo.cs` | `SupportedOSPlatform` for linux and macos added alongside `windows7.0` | NUnit 4.3 refuses an assembly whose platform list excludes the running OS | Maybe |
| S7 | `TestAppSettingsAttribute` (test side) | Replaced with a file-lock version | Named `Semaphore` is unsupported on Unix | No, test-only |
| S8 | `ManagedExtensibility.CurrentDomain_AssemblyResolve` (additive, `PluginAssemblyResolve.cs`) | After `Initialise`, the private handler is unsubscribed by reflection and re-subscribed behind a guard that skips satellite (`*.resources`) requests and re-entry. Anchor-only `XKPatch` items (Old equals New) in the shadow `GitUIPluginInterfaces.csproj` pin the handler's signature and its method-group subscription, so the build fails if upstream changes either; a missing handler also throws at runtime, and `PluginAssemblyResolveTests` pins the name | Off Windows `FileVersionInfo` parses every file as PE, and for any other file builds a `BadImageFormatException` (caught inside `FileVersionInfo`); under any UI culture that asks for a satellite (`en-NL` does, not only non-English ones) its localized message asks for one, raising the handler again until the stack overflows at startup | Yes, real bug on Linux and macOS |
| S9 | Azure DevOps plugin's `ApiClient.cs` (2 `XKPatch` items in the shadow plugin project; logic in the additive `XKAzureDevOpsAuth.cs`) | The password `git credential fill` returns goes as Bearer only when it is an OAuth access token (a JWT), otherwise as Basic, as git sends it; a response that is Azure DevOps's sign-in page (status 203, or HTML with a success status) throws `UnauthorizedAccessException`, so the adapter offers to open the settings | Upstream sends every stored credential as Bearer, which holds only for Git Credential Manager's OAuth token on Windows. Off Windows, git's helpers (`osxkeychain`, `libsecret`; question 6) return the personal access token the user typed, Azure DevOps answers as for an anonymous request with its sign-in page, and the build status failed with "'<' is an invalid start of a value" (seen on macOS, 2026-11-24) | Yes, probably: a PAT stored by GCM on Windows would meet the same Bearer (not checked) |
| S10 | `AppSettings.cs` (3 `XKPatch` items) and `CommonAssemblyInfo.cs` (2, in the app's project) | `ApplicationName` is "Git Extensions XK"; `SettingsFileName` stays `GitExtensions.settings`; the Debug check of the executable's name expects `GitExtensionsXK.exe`; the app's file properties name it | The app is a separate one (question 18): its titles and its local data folder come from `ApplicationName`. The settings file keeps its name because a repository's own `GitExtensions.settings` files are shared by a team, whichever app each member uses | No, it is the fork's name |

Rule: a new seam needs a line in this table, a reason, and a note on whether it is an upstream
candidate. Seams S2, S3 and S4 are bug fixes that would help upstream users on Linux too.

*Status 2026-12-31:* 10 seams with 18 `XKPatch` items in 6 upstream files; S10 is new, with the app's own name. Every
anchor is found on the fork base `9a3b270c9`, merged that day.
*2026-12-20 (fork base `31a52ca31`, merged that day):* the same 9 seams, every anchor found. Upstream's
`TextBoxWordBreakExtensions` (WinForms) is left out of the shadow `GitExtUtils`, with its tests. *2026-11-29 (fork base
`2d895ad4e`):* unchanged since 2026-11-24. Upstream split `AppSettings` into
files by category (`ce67fe93a`); the S1 and S2 anchors stayed in `AppSettings.cs`. *2026-11-24 (fork base `bd69886b7`):*
the seams patch 5 upstream files with 13 `XKPatch` items
(S1 4 and S2 1 in `AppSettings.cs`, S4 3 in `PathEqualityComparer.cs`, S3 1 in `DebugHelpers.cs`, S8 2 anchor-only in
`ManagedExtensibility.cs`, S9 2 in the Azure DevOps plugin's `ApiClient.cs`), and every anchor is found: the merged tree
builds. The merge brought upstream's `Setting<T>` refactor of `AppSettings.cs` (`c249cc986`), which left the anchors in
place; S1 and S2 stay the seams most likely to need work after a merge. Patches never cause a git conflict; a moved anchor
fails the build instead.

How to have fewer, in order of effect:

1. Offer the bug fixes upstream: S4, S2, S3, S8 and S9, and the `Lazy` defect below. If they are taken, 9 of the 18 items
   and `GitOutputEncodingWarmUp` go, leaving S1 and S10.
2. S1 stays as it is unless upstream takes a settings store. Considered and not done: a fork-side `GitCommands.Registry` and
   `GitCommands.RegistryKey`, which C# would pick over `Microsoft.Win32`'s for upstream's `GitCommands` code and so remove the
   4 items. It would also capture `DiffMergeTools/VsDiffMerge.cs` (`Registry.LocalMachine`), and nothing in the code would
   show the substitution, while today a moved anchor fails the build and names the file.
3. S10 is the app's name, so it stays. S5 and S6 are additive files and cannot conflict; nothing to gain.

### Files outside the fork folders

Not seams, as the build does not depend on them, but each is a change at an upstream path and can conflict with an upstream
merge.

| File | Change | Merge risk | Recommendation |
|---|---|---|---|
| `.github/workflows/xk.yml` | Fork-owned, added by the fork; commented out (`fc4d4ba5d`) | None | Stays off until the user sets CI up by hand; question 16 |
| `.github/README.md` | Added by the fork (2026-12-31): the fork's own readme, which GitHub shows instead of the root `README.md`, so upstream's keeps its text | Add/add conflict if upstream ever adds one (upstream has none on 2026-12-31) | Keep; on such a conflict, keep the fork's |
| `.github/SECURITY.md` | Added by the fork (2026-12-31, the user's decision): the fork's own security policy, which GitHub shows instead of the root `SECURITY.md`, whose reports go to upstream | Add/add conflict if upstream ever moves its policy there | Keep; on such a conflict, keep the fork's |
| `README.md` | A two-line note above upstream's first line that names the fork and links to its readme (2026-12-31, the user's decision), for those who open the root file outside GitHub | Low: only an upstream change to the first lines conflicts | Keep the note and take upstream's text below it |
| `.gitignore` | One line appended, `/.claude` (`735c6ae4d`, 2026-10-17) | Low: only an upstream change at the file's end conflicts | Keep and accept, or move the line to each clone's `.git/info/exclude`. User's choice |
| `CLAUDE.md` | Added at the root by the fork | Add/add conflict if upstream ever adds one (upstream has none on 2026-10-09) | Keep; on such a conflict, merge the fork's rules into upstream's file |

The 13 upstream workflows, commented out by `fc4d4ba5d` (2026-11-08), are back to the fork base's content since 2026-11-20.
Workflows the fork does not want are turned off on GitHub (`gh workflow disable "<name>"`, or Settings, Actions), never by
editing their files: that state lives on GitHub and survives merges, and it is the only way that stops scheduled workflows,
which GitHub runs from `master`.

### Upstream defects worked around in fork code

Not seams either: upstream's file stays as it is and fork code avoids the defect. Each is an upstream candidate, and the
workaround goes when upstream fixes it.

| Defect | Effect | Workaround | Upstream candidate |
|---|---|---|---|
| `src/app/GitCommands/Git/ExecutableExtensions.cs`: `_defaultOutputEncoding` is `new Lazy<Encoding>(() => GitModule.SystemEncoding, false)`, not thread-safe | When a process's first two git commands run on two threads at once (the browse window reads the refs and the commits in parallel when it opens), the second throws "ValueFactory attempted to access the Value property of this instance": an error window, and the repository does not load | `Core/Platform/GitOutputEncodingWarmUp.cs`, called first in `App.OnFrameworkInitializationCompleted` (the app and the headless tests): it creates the value on the UI thread through `GetOutputAsync` with an executable that throws instead of starting, so no process runs. If upstream's method stops reading the encoding before starting the executable, the warm-up throws at start-up instead of leaving the race open again | Yes: make the lazy thread-safe (drop `false`); upstream's WinForms app hits the same race when two threads run the first git commands |

## 6. Mapping WinForms to the new shell

For every upstream form or control that gets ported, the port is recorded in
`docs/xk/PORTING-MAP.md` with four columns: upstream file, new file, upstream commit the port was based on, and status
(`ported`, `partial`, `skipped: <reason>`, `windows-only`). This table is what makes upstream merges manageable.

`tests/xk/port-drift.sh` reads the table and lists upstream commits that touched a mapped file since its recorded commit.
It checks every file a row's "Upstream file" cell names and fails on a name it cannot find; `--files` prints what each
row resolves to. Until 2026-11-29 it checked only the first one, which left 22 upstream commits undecided until then.
Each listed commit must end as a row update: ported, skipped with a reason, or the row is marked `stale`. It runs with the
nightly verify job, so drift is visible without anyone remembering to look.

To find upstream forms no row names (as FormOpenDirectory, EmptyRepoControl and the process dialog's password input were,
until 2026-11-22), compare the names of upstream's `*.Designer.cs` files with the map after each upstream merge; the ones
left are base classes and helpers, or ported under another name.

**Parity rules** (from the UI parity plan, completed 2026-11-22; they still hold for every port):

1. **Upstream's designer files are the specification.** Item order, texts, icons, grouping and default sizes come from the
   `*.Designer.cs` of the form being matched; where possible a test reads them (`MainMenuParityTests`,
   `DialogKeysParityTests`, the settings label tests), so an upstream change fails a test instead of drifting silently.
2. **Reuse upstream's assets, never copy them.** Icons from `Images.resx` and `Resources/Icons` (already linked), texts from
   upstream (and so its translations), colors from the theme files.
3. **Same layout on every OS.** Keep the Windows layout on Linux and macOS; adapt only what the OS dictates (Cmd keys, the
   macOS menu bar; `MACOS.md`).
4. **Behavior first where they conflict.** A feature the Avalonia app has that upstream shows elsewhere moves to where
   upstream shows it (usually a context menu), rather than being removed.
5. **Each step is checked against the original** and recorded in `PORTING-MAP.md`: by a screenshot of the running app
   (`XK_SCREENSHOT`), and on a Mac, where the original cannot run, by the designer files, then reference pictures, then a
   Windows machine (`MACOS.md`, section 6). Say which of these a step was checked against.

## 7. Milestones

M0 (foundations), M1 (application shell), M2 (engine services), M3 (read-only browsing), M3.5 (revision graph), M4 (write
operations), M5 (settings, themes and hotkeys) and M6 (plugins and scripts) are done: their exits are met on Windows and
macOS by local runs, and on Linux by CI's only run (2026-11-08). The part of their exits that CI was to prove on every push
waits for CI, which the user sets up by hand later (question 16). Their history is in git and in `PORTING-MAP.md`.

### M7. Packaging and distribution

Exit: installable builds for Windows (existing installer), Linux (AppImage, and a `.deb` or
`.rpm`), and macOS (`.app` in a `.dmg`), with signing as far as the platform needs.

- Windows: upstream WiX installer keeps working for the WinForms app. The Avalonia app has its own per-user installer
  beside it (decided 2026-11-24: side by side, WiX 3 as upstream, per user).
- Linux: AppImage first, since it needs no distro packaging.
- macOS: code signing and notarization need an Apple developer account (question 8).
- Shell extension and the Console tab's ConEmu are Windows-only and stay out of the Linux/macOS builds; ConEmu ships with
  the Windows build of the Avalonia app.

Done: `src/xk/eng/publish-app.sh <rid>` publishes the app self-contained and packs it per OS: for Windows a zip and,
only when run on Windows, a per-user `.msi` (`src/xk/eng/Installer.wxs`, built with WiX 3's `heat`, `candle` and
`light` from the NuGet cache, so no Visual Studio is needed; into `%LOCALAPPDATA%\Programs\GitExtensions-xk` with a
Start menu entry; it writes nothing under upstream's `HKCU\Software\GitExtensions` and registers no shell extension, as
upstream's `InstallDir` and its extension's CLSID belong to an installed Git Extensions, and neither does the app: its
machine-level values are in `HKCU\Software\GitExtensionsXK`); for
Linux a tarball with a `.desktop` entry and icon, an AppImage (`appimagetool`), a `.deb` (`dpkg-deb`, the app in
`/usr/lib/gitextensions-xk` and the command `gitextensions-xk`) and an `.rpm` with the same tree (`rpmbuild`, its
dependencies by library name so one package serves openSUSE and Fedora), the last three only when run on Linux; and a
`Git Extensions XK.app` bundle (`.icns`, ad-hoc signed) as a zip and a `.dmg` for macOS. The app starts itself again through the
AppImage file, not its temporary mount (`AppExecutable`). What is left is section 12.3.

### M8. Feature parity and retirement (optional)

Exit: the Avalonia app covers the WinForms app's features, or the decision is made to keep both.

The parity part is done (section 2). Left: the decision whether the WinForms app is retired or both are kept; section 9
has no open question left to wait for.

## 8. Testing strategy

| Layer | Tool | Runs on | Notes |
|---|---|---|---|
| Shared core unit tests | NUnit, the shadow `GitCommands.Tests` | Windows, Linux (WSL), macOS | Upstream tests, plus `XKLinux*.cs` counterparts, each ignored test with a reason. One upstream test is skipped on every OS, Windows included: `AsyncLoaderTests`' switch to the main thread needs the synchronization context that WinForms' `Form` installs, which the shim's `Form` does not |
| Other non-UI upstream unit tests | NUnit, 11 shadow test projects (Extensibility, GitExtUtils, ResourceManager, plugin and build server tests) | Windows, Linux, macOS | One upstream Gitlab test is skipped on every OS, as upstream |
| Upstream merge check | `tests/xk/verify-upstream.sh` | By hand, before each merge | Builds and tests shadow projects against `upstream/master` in a temporary worktree. Not nightly: GitHub runs scheduled workflows from the default branch, which stays `master` (question 13) |
| App unit tests (view models) | NUnit, `GitExtensions.XK.Core.Tests` | Windows, Linux, macOS | |
| App UI tests | Avalonia.Headless, `GitExtensions.XK.App.Tests` | Windows, Linux, macOS | Tests that run the real `GitOutputRunner` belong here: its command log needs the threading context the app sets |
| App visual check | Screenshot via `XK_SCREENSHOT` | Windows, Linux, macOS | Manual review, and an artifact in CI once it runs. The aid renders the content only, without title bar or native menu bar. Run it with `GITEXTENSIONS_XK_USER_DATA` on a scratch folder, so the real settings stay untouched |
| macOS checks at the screen | The real app, by hand | macOS | `MACOS.md`, section 10 |
| Windows checks that need a person | Pageant, taskbar, Explorer and others | Windows | `MACOS.md`, section 7, and section 12.2 |
| Git behavior | Real temporary repositories | Windows, Linux, macOS | As upstream does. macOS needs the Command Line Tools |
| Drift checks | `port-drift.sh`, `xk-drift.sh`, `verify-upstream.sh` | By hand at each sync, on any OS (bash 3.2 on macOS since 2026-11-29) | Upstream changes to ported files and to mirrored tests are reported, not discovered by accident |

Principle: no test is excluded silently. A Windows-only test is an `XKPlatformSkips.cs` entry
with a reason, and so is a test that needs WinForms itself, which is skipped on every OS. A Linux-only expectation
is an `XKLinux*.cs` test, and a macOS-only one an `XKMac*.cs` test.

## 9. Open decisions (need the user)

These change the plan. Each has a recommendation, but the choice is the user's. Decided questions keep their number and
are listed with their outcome at the end, as code and the other documents refer to them.

None is open.

Decided:

1. Scope: core workflows first, as close as possible to the WinForms app; full parity optional (2026-10-03). Since done.
2. First target OS: Windows, Linux and macOS together (2026-10-03).
3. Upstream strategy: shadow projects only, no seam pull requests upstream (2026-10-03).
4. macOS hardware runs: routine since development moved to a Mac (2026-11-08). Translations (the second question 4):
   upstream's `.xlf` files reused as they are (2026-10-09).
5. Plugins off Windows: non-UI plugins first, upstream's WinForms plugins built for the new shell, third-party WinForms
   plugins not loadable and listed with the reason (2026-10-09).
6. Credentials on Linux and macOS: git's own credential helpers (`osxkeychain`, `libsecret`), chosen in Settings > Git config
   (2026-10-09).
7. Branch-name rule and commit-message line endings: upstream's behavior on each OS, as the app has it (2026-11-22).
8. No Apple developer account for now (2026-11-22): macOS builds are ad-hoc signed, and a downloaded copy needs
   `xattr -dr com.apple.quarantine "Git Extensions XK.app"`, which is said wherever a build is offered. Revisit before the app
   is offered to other people.
9. Maintainer: KProskurdin, who merges upstream when needed rather than on a fixed cadence (2026-11-22; section 11.3).
10. Terminal on Linux and macOS: a terminal command setting, with the OS default when it is empty (Terminal on macOS,
    `$TERMINAL` or `x-terminal-emulator` on Linux) (2026-11-22).
11. macOS evidence: overtaken by real runs on a Mac (2026-11-08).
12. Where the work runs: the Mac and the Windows machine, and Linux through WSL on the Windows machine (2026-11-22).
13. Default branch: stays `master` (2026-11-22). So the nightly upstream check (a scheduled workflow) cannot run; syncs are
    checked by hand with `verify-upstream.sh`.
14. Reference pictures of the WinForms app: in the repository, `docs/xk/reference/windows/<form>[-<page>].png`, taken on
    the Windows machine (2026-11-22; section 12.2).
15. macOS menu bar: the system menu bar, generated from the window's menu (2026-11-20, done: `SystemMenuBar`).
16. CI: off on purpose for now; the user sets it up by hand later (2026-11-24). Until then `xk.yml` stays commented out,
    nobody (the user or an agent) turns it back on or "fixes" it, and every status report says which OS ran. Setting it up
    is the user's: enabling Actions on the fork, turning the unwanted upstream workflows off on GitHub
    (`gh workflow disable "<name>"` for each, or Settings, Actions), and turning `xk.yml` back on. Notes for then: the
    nightly `schedule` cannot run while the default branch is `master` (question 13), so `workflow_dispatch` and push to
    `feature/**` are what is left; the open failures of its only run are in `MACOS.md`, MAC1.
17. The base of the view models: CommunityToolkit.Mvvm (2026-11-13); the core's own `ObservableObject` was replaced by it.
18. A separate app with its own name (2026-12-31): Git Extensions XK, executable `GitExtensionsXK`, `XK` (`xk` in paths) in
    the code. It has its own settings, which start empty: `GitExtensionsXK` in `%APPDATA%` and `%LOCALAPPDATA%`, `~/.config`
    and `~/.local/share`, or `~/Library/Application Support`, and on Windows `HKCU\Software\GitExtensionsXK`. Shared with Git
    Extensions on purpose: a repository's own `GitExtensions.settings` files, and the registry values that only its Explorer
    and Visual Studio extensions read (`XKRegistryKey`). Upstream's texts that say "Git Extensions" stay, as they are the
    keys of its translations. The links to the project, its issues and crash reports, and the packages' homepage go to the
    fork's repository (`AppIdentity.RepositoryUrl`); the manual, wiki, translation and donation links stay upstream's.

## 10. Risks

| Risk | Impact | Mitigation |
|---|---|---|
| Upstream GitUI churn breaks ported forms faster than they are ported | High | `PORTING-MAP.md` and `port-drift.sh`; port changes at each sync |
| Avalonia API changes between majors | Medium | Pin versions in `Directory.Packages.props`; upgrade deliberately |
| Windows or Linux breaks unnoticed while CI is off | High | Accepted until the user sets CI up (question 16): local runs on Windows and Linux (WSL), and a status report that names the OS |
| The WinForms app, the parity reference, cannot run on a Mac | Medium | Designer files, then reference pictures, then a Windows machine (`MACOS.md`, section 6) |
| Seams grow beyond what `XKPatch` can carry | Medium | Each seam is in section 5; more than about 10 means revisiting the approach |
| Upstream test changes make Linux counterparts stale | Medium | `xk-drift.sh` in the nightly job; `XKLinux*.cs` tests have the upstream test name in their comment |
| WinForms-only features (shell extension, ConEmu, WiX) confuse users on other OSes | Low | Documented as Windows-only; their menu items are hidden on other OSes |
| Reimplemented form logic drifts from upstream without anyone noticing | High | `port-drift.sh` in the nightly job; `PORTING-MAP.md` rows marked `stale` block the milestone exit |
| `WinFormsShim` grows with every new shared use of WinForms, and its stand-ins drift from real behavior | Medium | Measure the member count (11.2); each new member needs a note on what the real type does |
| Terminal, diff-tool and shell launch behave differently on each OS | Medium | Question 10; per-OS tests where the OS allows |
| A terminating exception on the UI thread itself is only traced: no thread is left to show it on | Low | Accepted; every other unhandled exception gets upstream's bug report |

## 11. Long-term mergeability

Upstream changes will keep arriving for as long as the fork exists, and the fork may never be
merged back. Mergeability is therefore a property the project keeps, not a phase it passes.

### 11.1 Rules (also in `CLAUDE.md`)

- No upstream file is edited. The seams in section 5 are the only exceptions, and each is carried
  by `XKPatch` or an additive file.
- No renames, moves, reformatting or cleanups of upstream code. Those are the changes that conflict
  with everything else.
- No new public types or members in upstream projects. `GitExtensions.Extensibility` is not changed.
- Upstream test files are not edited. Windows-only tests are skipped with a reason; Linux
  expectations are separate tests.
- All new code is in fork-owned folders, and fork-owned folders never import upstream code by
  copying it.
- Logic in upstream forms is reimplemented, never moved out. Moving it edits an upstream file, and
  the copy in the fork then diverges silently. Every reimplementation has a `PORTING-MAP.md` row.
- Upstream settings keys, value names and file formats are read as they are. The fork does not
  rename or migrate them in the shared core. Only where the app keeps its own differs (question 18).

### 11.2 Measures (checked on every sync)

| Measure | Target | How it is measured |
|---|---|---|
| Upstream files modified | 0, apart from the files listed in section 5 | `git diff --name-only <fork-base> HEAD -- . ':!src/xk' ':!tests/xk' ':!docs/xk' ':!GitExtensions.xk.slnx' ':!.github/workflows/xk.yml' ':!.github/README.md' ':!.github/SECURITY.md'` lists only the files in section 5's tables |
| Seam count | at most 10 | Rows in section 5 |
| Seam anchors intact after upstream merge | 100% | Build fails if an anchor is missing; `verify-upstream.sh` |
| Shadow build and tests on current upstream | pass | `tests/xk/verify-upstream.sh` |
| Time to sync one upstream batch | under 1 day for a batch of 50 commits | Recorded in the sync log |
| Ported forms out of date | listed | `PORTING-MAP.md` rows whose upstream file changed since the recorded commit |
| Mirrored tests out of date | listed | `xk-drift.sh` output: `XKLinux*` and `XKPlatformSkips` entries whose upstream test changed |
| `WinFormsShim` member count | not growing faster than the ported surface | Count of public members in `Shim.cs` and the `WinFormsShim` folder, recorded in `SYNC-LOG.md` |
| Upstream WinForms references in shared projects | 0 new per sync | `git grep` of `System.Windows.Forms` in the shared upstream folders, compared to the last sync |

### 11.3 Sync cadence and procedure

- **Cadence:** when the maintainer chooses (question 9). A sync that has not happened for 3 months is recorded as overdue in
  `docs/xk/SYNC-LOG.md`, as the risk of a hard merge grows with the gap.
- **Procedure:**
  1. Fetch `upstream/master`.
  2. Run `tests/xk/verify-upstream.sh`. Read the failures before merging anything.
  3. If the shadow build or a seam fails, fix it in `src/xk` on the fork branch first.
  4. Merge `upstream/master` into the fork branch (merge, not rebase, so history is kept). Branch
     model: `master` mirrors `upstream/master` and is moved by the user only (fast-forward);
     `xk/main` is the fork's integration branch; feature work branches from `xk/main`. The
     sync merges `master` into `xk/main`. Automation does not create, move or commit branches.
  5. If the merge added an upstream workflow, turn it off on GitHub (`gh workflow disable "<name>"`); a new workflow
     starts enabled, and the fork's workflow files stay as upstream has them (section 5).
  6. Run the test suites locally on the machine at hand, and confirm the other OSes in CI, or by hand (Linux in WSL).
  7. For each upstream commit that touched a ported form, update `PORTING-MAP.md`: port it, or
     record that it was deliberately skipped, with the reason. Compare upstream's designer file names with the map
     (section 6) for new forms.
  8. Append a line to `SYNC-LOG.md`: date, upstream commit, number of commits, seam status.
- **Catch-up:** if the fork has been out of sync for a long time, catch up in batches of about
  200 upstream commits, verifying after each batch, rather than one large merge.

### 11.4 When something breaks

- A seam anchor moved: the build fails and names the file. Update the seam in `src/xk`; do not
  copy the upstream file. If the anchor is now gone (the code was rewritten), re-evaluate the seam
  against the new code and update section 5.
- A ported form changed upstream: the `PORTING-MAP.md` row shows it. Decide per change: port it,
  or skip it with a reason.
- An upstream type used by the shadow build was removed: the shadow build fails at compile time.
  Remove the reference from the shadow project or add a stand-in in `WinFormsShim`, and record it.
- The upstream `Extensibility` interface version changed: check whether the fork's plugins still
  load; do not change the fork's copy of the interface.

### 11.5 If the fork is never merged upstream

The fork then owns its own release line. Everything above still applies, and in addition:

- Keep the fork's own CI running (`.github/workflows/xk.yml`) once the user has set it up (question 16), and run
  `verify-upstream.sh` before each merge. Without them, the first sign of drift is a failed merge.
- Keep the sync log current; it is the record of how far behind the fork is.
- The maintainer is named in section 9, question 9; name a fallback there too. A fork with no one syncing it degrades
  within a few months of upstream change.

### 11.6 Milestone exit criteria (added to each milestone)

Each milestone's exit criteria include a sync: `verify-upstream.sh` passes on the current
`upstream/master`, the measures in 11.2 are reported, and `SYNC-LOG.md` has an entry for the
sync that was done during the milestone.

## 12. Remaining work

### 12.1 User actions

1. Set CI up by hand, when wanted (question 16; `MACOS.md`, MAC1). It is off on purpose until then.
2. The next upstream sync, when wanted (section 11.3; overdue after 3 months, i.e. after 2027-03-20).

### 12.2 Checks not run yet

1. **CI** (question 16): off on purpose until the user sets it up. In its only run (`42521621315`, 2026-11-08) Windows'
   shadow tests failed and the screenshot job hung on every OS; the causes are not known (`MACOS.md`, MAC1).
2. **Linux at the screen:** the suites pass in WSL (2026-11-22), and the packaged app starts under WSLg and shows the
   browse and settings windows (2026-11-24, by the screenshot aid, see 12.3). Not done by a person: clicking through the
   app, "New instance", and Git config's own editor started from the AppImage.
3. **On a Mac, at the screen:** `MACOS.md`, section 10. The core and app suites ran on the merged tree on 2026-11-29 (core
   1536, app 890, all passing) and again after that day's ports (core 1550, app 897), and the shadow suites
   (`run-tests.sh`: 12 projects, 3931 pass, 226 ignored with reasons), all passing. At the screen, also the ports of 2026-11-29 (`SYNC-LOG.md`): the Bisect
   tree, the remote cloud in the grid's labels, "Copy AI prompt", and deleting the main worktree being refused.
4. **Reference pictures** (question 14). Taken 2026-11-24 on Windows by `tests/xk/reference-pictures.ps1` from
   upstream's WinForms app built from this tree (Release, run portable on a demo repository, so no user setting is
   touched): 49 pictures in each theme (`<form>[-<page>].png`, `-dark` for the dark theme) in
   `docs/xk/reference/windows/`: the browse window with each tab, the commit window, every settings page, and 17
   dialogs. Rerun the script after an upstream merge that changes these forms. Taken by hand the same day, as the script
   cannot: the output window (`FormProcess.png`: a scripted click does not run a dialog's command, and on this machine a
   remote operation stops at Pageant first) and a plugin's settings page (`FormSettings-Plugins-Deleteobsoletebranches.png`:
   the `settings` verb loads no plugin, so Settings was opened from a browse window). Retaken by the script on
   2026-11-24 after the merge of `bd69886b7`, from a Release build of the merged tree: 98 pictures, 29 of them changed
   (among them the Git > Advanced page's new value lists); the two taken by hand were not affected by the merge.
   **Due again** after the merge of `2d895ad4e`: the Diff viewer page (`FormSettings-GitExtensions-Detailed-Diffviewer`,
   "Max file size for diff view") and the Delete obsolete branches plugin's page (taken by hand, its new "Include agentic
   session refs"); after the merge of `9a3b270c9`: `FormClone` (its new "Clone options" group).
5. **On Windows, at the screen.** Done 2026-11-24 by the user, all passing: the Shell extension page and the Explorer
   menu; the Checklist's Repair buttons for git, the linux tools and PuTTY (not the install folder's, which would point
   upstream's `InstallDir` at this app; side by side, question of 2026-11-24 in M7); the PuTTY windows against a real server
   and Pageant; Narrator on the tool buttons and the lists' rows; both apps showing the same settings (shared until 2026-12-31, question 18); "Open local
   repository", the empty repository panel, and the output window's input box with plink's host key question.
6. **On Windows, at the screen, the features ported from `bd69886b7`** (2026-11-24; the headless tests cover their logic
   only, and computer use was not available to run them):
   1. Merge branches with "Squash commits" on and "Do not commit" off: the commit window opens with the merge message.
   2. Grid menu > Advanced > "Edit commit by creating a fixup commit and squash-rebase...": committing the staged change
      runs the rebase, which folds it into the selected commit.
   3. A conflict where one side deleted the file, then Merge: the question has "Diff base with modified", which opens
      the difftool and leaves the question open.
   4. A splitter moved in a maximized commit window is where it was when the window opens maximized again.
   5. `compare <first> <second>` from the command line opens the diff window on the two commits.
   Done: the Git > Advanced page in the real app (screenshot aid, `XK_SCREENSHOT_WINDOW=settings:Fast-forward
   behavior`), which found two defects, both fixed: the settings search did not find the page before it was shown, and
   its values waited for the Config page's tool lists (about 25 seconds on this machine).
7. **At the screen, the features ported at the merge of `2d895ad4e`** (2026-11-29; logic covered by the tests): "Max
   file size for diff view" (0 shows a large file without asking); difftastic's side-by-side width filling the viewer
   with the diff font; the blame and file history windows reopening with the commit information's splitter where it was
   left; Delete obsolete branches with "Include agentic session refs", its warning and the deletion.
8. **At the screen, the features ported at the merge of `31a52ca31`** (2026-12-20; logic covered by the tests): locked,
   deleted and prunable worktrees in the left panel (icons, gray text, tooltips); the output window's title with git's
   progress; an interactive rebase together with the date options, and "Autosquash" on by default; "Agentic session refs
   filters" on the "Browse repository window" page; on Windows, the repository's folder can be deleted while the Pageant that the
   app started runs. The reference pictures of `FormPush`, `FormManageWorktree` and the "Browse repository
   window" page are due again (item 4). Ported after the merge, the same day: worktrees in folders in the left panel, the
   worktree badge on a branch with "Show worktree" and "Show branch"; the filters of the worktrees dialog and of the push
   dialog's multiple branches tab; "Stage hunk", "Unstage hunk" and "Reset hunk" with Shift+S, Shift+U and Shift+R; a
   range of files selected by dragging the mouse (with Cmd on macOS to add to the selection); and the word keys (Option
   with Left or Right on macOS) stopping at punctuation in text boxes, with a triple click selecting all.
9. **The features ported at the merge of `9a3b270c9`** (2026-12-31; logic covered by the tests on Windows). At the screen:
   the access keys of the clone, create tag and checkout branch windows (Alt and the letter moves the focus or chooses);
   the worktrees drop-down with a worktree on a share that is offline. On an ARM64 Windows: no Console tab and no Console
   style page.
10. **macOS after that merge:** the suites ran on Windows and Linux (WSL) only.
11. **A test that failed once on Linux** (2026-12-31): `The_commit_pickers_button_picks_a_commit_in_the_choose_commit_window`
    waited 30 seconds for the choose commit window's commits in one of three full runs, and passed in 58 repeats, 34 of
    them under load. Cause not known.

### 12.3 M7, packaging and distribution

1. Real signing and notarization, once an Apple developer account exists (question 8: not for now).
2. Trying a downloaded, quarantined macOS package (`MACOS.md`, MAC5).
3. The Linux packages. Done 2026-11-24 in WSL (openSUSE Tumbleweed, with the real `appimagetool`, `dpkg-deb` and
   `rpmbuild`): `publish-app.sh linux-x64 ~/xk-publish` builds all four; the AppImage starts under WSLg and opens a
   repository; the `.rpm` installs with `zypper install --allow-unsigned-rpm`, `rpm -V` is clean, and the installed
   `gitextensions-xk` opens the browse and settings windows. Every package now has plain modes (folders 755, files
   644, only the app host and `createdump` executable), which `appimagetool` asked for. Left: installing the `.deb` with
   `apt install ./<file>.deb` on a Debian or Ubuntu (this machine has only openSUSE); "New instance" and Git config's own
   editor from the AppImage, at the screen; `lintian` and `rpmlint` (optional). In WSL `appimagetool`'s own download of
   its runtime never connected, so the run passed `APPIMAGE_RUNTIME` (see the script's notes).
4. The Windows installer. Done 2026-11-24 on Windows (M7): the `.msi` installs without administrator rights beside an
   installed Git Extensions 7.2.1.7, whose `InstallDir` stayed as it was; the installed app opens a repository (screenshot
   aid); a 0.2 package replaces 0.1 (one product, same files); uninstalling leaves no folder, shortcut or registry key.
   By the side-by-side decision it has no Explorer shell extension of its own: the Shell extension page works with an
   installed Git Extensions' files. Left, optional: signing the `.msi`, and an installer UI (it installs with Windows
   Installer's progress window only). Not tried on Windows on Arm (`win-arm64`).

### 12.4 M8, retirement (optional)

The decision whether to retire the WinForms app or keep both.

### 12.5 Open decisions (section 9)

None. Question 16 (CI) was decided on 2026-11-24: off on purpose, set up by hand by the user later. The others were
decided by 2026-11-22.

### 12.6 Parity review of 2026-12-03

A side-by-side review of both apps on a demo repository (decisions in `PORTING-MAP.md`, FormBrowse and FormSettings notes).
Every item of the review is fixed. Left out on purpose: telemetry and the update check.
