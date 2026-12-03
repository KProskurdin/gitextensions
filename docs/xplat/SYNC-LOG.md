# Upstream sync log

Record of every check against upstream (`gitextensions/gitextensions`, `upstream/master`) and every merge of upstream into
the fork. Procedure and targets: `docs/xplat/PLAN.md` section 11.

Add one row per check or merge to the table below, newest last: what was checked, on which OS, the result, and what changed
in the fork because of it. Work on the fork itself is recorded in git history, not here. Trimmed on 2026-11-24 to the checks
and the items still open; the full entries before that are in git history.

## Current state

| Item | Value |
|---|---|
| Fork base (last upstream commit the fork contains) | `2d895ad4e` fix(RevisionReader): skip additional gitlog record (merged 2026-11-29, `373c7f3f8`) |
| Upstream `master` at last check | `2d895ad4e` (2026-11-29, the fork base) |
| Fork changes in upstream folders (`src/app`, `src/plugins`, `tests/app`, `setup`, `eng`) | 0 |
| Changes at other upstream paths | `.gitignore` (one line) and `CLAUDE.md`; `PLAN.md` section 5 |
| Seams (PLAN.md section 5) | 9 |
| Next sync | When the maintainer chooses (PLAN.md section 9, question 9); overdue after 3 months without one |
| Maintainer | KProskurdin (PLAN.md section 9, question 9) |

## Open from the last merge

Kept in `PLAN.md` section 12.2 (items 3, 4, 6 and 7): the reference pictures of the two forms the
merge of `2d895ad4e` changed (the Diff viewer settings page, the Delete obsolete branches plugin's page); and the ported features at the
screen, among them this merge's: "Max file size for diff view", difftastic's width, the blame splitter kept, and "Include
agentic session refs". Every suite passes on the merged tree: macOS 2026-11-29, Windows and Linux (WSL) 2026-12-03.

## Checks

| Date | Upstream | OS | Result | Fork changes |
|---|---|---|---|---|
| 2026-10-03 | `52d08e996` (17 ahead) | Linux (WSL) | `verify-upstream.sh` pass: 3369 passed, 144 skipped with reasons. The 4 upstream changes to mapped files (GPG display, grid tooltip, `FormCommit` layout, `FormClone` submodule option) read and skipped with reasons in `PORTING-MAP.md` | Every row rebased to `52d08e996`; seam count 7 |
| 2026-10-06 | `52d08e996` | Windows | `port-drift.sh`: 34 rows, none with upstream changes | None |
| 2026-10-11 | `afc512395` (18 ahead) | Windows | The script's steps by hand: 3506 passed, 1 failed (the known `AsyncLoaderTests` failure on Windows); `port-drift.sh`: 93 rows, none with upstream changes | The app tests run from an empty temporary folder with `GIT_CEILING_DIRECTORIES`, after a test run wrote `http.proxy` and a branch into this repository (since removed) |
| 2026-11-08 | `c584b9740` (55 ahead) | macOS | `verify-upstream.sh` pass: 3902 passed, 222 ignored; `port-drift.sh`: 132 rows, 12 with upstream changes | 8 `RecentRepoSplitterTests` methods skipped (Windows paths); the script fixed for macOS's linked temporary folder; seam count 8 |
| 2026-11-13 | none | none | Measure 11.2 widened to every path: the earlier "upstream files modified 0" missed the commented-out workflows (since restored) and `.gitignore` | `PLAN.md` section 5, "Files outside the fork folders" |
| 2026-11-20 | `17213fe3f` (73 ahead) | macOS | `verify-upstream.sh` pass after 4 skips: 12 of 12 projects, `GitCommands.Tests` 3421 passed, 174 skipped | The 4 `TryRemoveWorktree` tests skipped (item 3 above) |
| 2026-11-24 | `afc512395` (this Windows clone; `17213fe3f` not fetched here): `ApiClient.cs` unchanged since the fork base | Windows | Azure DevOps plugin tests 60 of 60 | Seam S9 (Azure DevOps credentials off Windows); seam count 9 |
| 2026-11-24 | `bd69886b7` (76 ahead) | Windows | `verify-upstream.sh` pass: 12 projects build; 11 pass, `GitCommands.Tests` 3565 of 3567 (1 skipped, 1 failed: the known `AsyncLoaderTests` failure on Windows). Every seam anchor found; `ApiClient.cs` (S9) unchanged. `port-drift.sh`: 147 rows, 16 with upstream changes (item 6 above). `xplat-drift.sh`: 5 mirrored classes changed (items 1, 2, 4, 5 above, and `ExecutableTests`) | `XplatLinuxExecutableTests` accepts a `TaskCanceledException` as upstream's `92716105e` does. The run needed `core.longpaths` for upstream's long test file names (passed by `GIT_CONFIG_COUNT`), and left its worktree folder (a process held a file), removed by hand |
| 2026-11-24 | `bd69886b7` merged into `feature/cross-os-ui` (no conflicts) | Windows; Linux (WSL) | Windows: core 1530, app 890, shadow 12 projects build and 11 pass, `GitCommands.Tests` 3565 of 3567 (the known `AsyncLoaderTests` failure). Linux: `GitCommands.Tests` 3424 passed, 174 skipped; the new upstream tests (`IsGitFsMonitorDaemon`, `TryFindShellInGitDir` order, main worktree) pass there without skips. `port-drift.sh`: 147 rows, 0 with upstream changes, 0 stale | Fork code follows upstream's API changes: `Setting<T>.Value` for 5 settings, `ObjectId.Parse` as a lambda (new span overload), `LoadGpgInfoAsync` token, `HandleConflictSelectSide`'s error text. The 20 upstream commits on the 16 ported files decided, every row rebased to `bd69886b7` (`PORTING-MAP.md` notes): ported `656a626c1`, `8622a8464`, `af8e3a7e5`, `939de0a12`, `68a9100a9`, `a8cb9e786`, `bd69886b7`, `2dc467adf`, `a816fb0cd`, `1586a6db1`, `c422c7771`; already so `54f96efab`, `84bbeb91e`, `5c18f5bce`, `e2a7dc3ab` (but `.avif`); refactors only `c249cc986`, `813f48be0`; not applicable `71b8548e8` (no index watcher), `cfdef343c`, `c175c97ad` (WinForms fixed heights), `45843dd71` (no embedded browser). POSIX `TryRemoveWorktree` tests in `XplatLinuxCommandsTests` |
| 2026-11-29 | `2d895ad4e` (8 ahead; not merged) | macOS | `port-drift.sh` found to check only the first file of a row's "Upstream file" cell, so 95 of 147 rows were checked in part since the map began. Fixed to check every file a cell names (384); on the fork base `bd69886b7` the fixed script found 58 rows with 36 upstream commits after their base, 14 of them decided at the merge of 2026-11-24 and 22 never decided. After the work below: core 1550, app 897, all passing | The 22 decided, 58 rows rebased to `bd69886b7`, notes in `PORTING-MAP.md`. Ported: `065da3680` and `645715232` (the main worktree is never deleted; removal through git), `554c33041` (`SessionRefsFilters`, "Show agentic sessions"), `35ae6a77f` (GPG "Loading data..."), `c584b9740` (bisect labels after their image, skipped refs labelled), `1cdac5aba` (the settings level kept per page), `130f9ba7d` (untracked files' setting read after the settings), `a9c0918f4` (the remote cloud; not its arrow layout rework), `750cf7349` (the Bisect tree), `b862ae895` (Copy AI prompt, the Detailed page's prompts). Already so: `f425acf4a`, `1b5d6c659`; through the shadow projects: `1a80a42d3`, `c54e27e85`, `e2bd84b07` (the fork's default and a comment followed); not applicable: `1f4c48971`, `5e40ffe58`, `1c98cad37` (WinForms), `6c01caffe` (ConEmu), `e1a5c00c7` (no index watcher), `be3a5c940` (the prompt window takes typed answers), `c07913203` (no owned settings caches) |
| 2026-11-29 | `2d895ad4e` (8 ahead; not merged) | macOS | `xplat-drift.sh` made to run on bash 3.2 and macOS's regular expressions (no `\b`, which had made every class look missing), and to check every file of a partial class (it took the first one found). 23 mirrored classes: 0 need review on `2d895ad4e`; with an earlier base it lists the three the merge of 2026-11-24 reviewed (`CommandsTests` through `CommandsTests.TryRemoveWorktree.cs`, `ExecutableTests`, `GitModuleTests`) | None |
| 2026-11-29 | `2d895ad4e` (8 ahead; not merged) | macOS | `verify-upstream.sh` pass: 12 of 12 projects build and pass, 3961 passed, 226 ignored with reasons (`GitCommands.Tests` 3442 and 174); every seam anchor found, also in the `AppSettings.cs` that `ce67fe93a` split | None |
| 2026-11-29 | `2d895ad4e` merged into `feature/cross-os-ui` (`373c7f3f8`) | macOS | Core 1553, app 899, shadow 12 of 12 projects 3965 passed (226 ignored with reasons), all passing. `port-drift.sh`: 23 rows had upstream changes, now 0; `xplat-drift.sh`: 0 of 23 mirrored classes. Every seam anchor found | Fork code follows upstream's API: `CommitInfoPosition` and `ShowSplitViewLayout` are `Setting<T>` (`.Value`). The 5 commits decided, the 23 rows rebased to `2d895ad4e`: ported `6b4f8bd55` ("Max file size for diff view"), `90c14ca0b` (difftastic's width from the font), `b1fba546b` (the blame and file history windows keep the blame splitter; `SplitterTracker` got upstream's default distance), `f00065009` ("Include agentic session refs"; the window moved to MVVM, `DeleteUnusedBranchesViewModel`); refactor only `ce67fe93a` (AppSettings in files by category; a fork test that read `AppSettings.cs` reads every part). A blame test took its mouse point before the splitter's first layout and now waits for it |
