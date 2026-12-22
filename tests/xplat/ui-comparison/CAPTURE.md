# How the capture works

`common.ps1` starts one app in a slot, acts through UI Automation and posted window messages (never the real mouse or
keyboard), and saves each window as `<name>.png` with its controls in `<name>.txt`. `fixtures.ps1` makes the repositories
with fixed dates, so both apps see the same commits. Git commands come from `GIT_TRACE2_EVENT`.

| Script | Names | Selects with |
|---|---|---|
| `capture-main.ps1`, `capture-menus.ps1` | `main-rich-*`, `menu-*` | |
| `capture-states.ps1` | `main-state-*`, `commit-state-*` | `-Only`, `-Window main\|commit` |
| `capture-dialogs.ps1` (from the menus) | `dlg-*` | `-Set main\|second`, `-Only` |
| `capture-verbs.ps1` (from the command line) | `verb-*` | `-Only` |
| `capture-settings.ps1` | `set-*` | `-From`, `-To` (page numbers) |
| `capture-context-menus.ps1` | `ctx-*`, `left-open`, `v-*` | `-Set grid\|left\|diff\|commit\|viewer` |
| `capture-dropdowns.ps1` | `drop-*` | `-Set main\|commit` |
| `capture-use-cases.ps1` | `op-<name>-<step>-*`, `win-*` | `-Only`, `-List window-cases.ps1` |

## Hidden and visible desktops

The fork works on a hidden desktop, five jobs at a time. Upstream's plain dialogs do too, three at a time. Upstream's main
window, message boxes, menus and settings need the visible desktop: on a hidden one its grid reports no positions and every
settings page shows "Checklist". Run at most two of those at once, and its settings alone.

`run-all.ps1` compares the user's settings, registry key and `.gitconfig` before and after. The apps run on copies with their
own settings: upstream through `IsPortable`, the fork through `GITEXTENSIONS_XPLAT_USER_DATA`.

## When a job fails

- Read `<out>/logs/<app>-<job>.log`, then run that job alone with `run-jobs.ps1`.
- "did not close" after Undo last commit is normal: it is a yes/no question, and the script starts the app again.
- "no row …": the grid finds rows by the start of the subject; use a wildcard for a subject with quotes (`'Merge branch*'`).
- "no menu" in `capture-dropdowns.ps1` for upstream: its toolbar buttons have no names, so `$places` holds their positions in
  pixels at 150 % and a window of 1800x1100. Take new ones from `drop-commit-state.png` or `main-rich-commit.png`. The fork's
  buttons are found by `x:Name` in `$names`; a renamed button needs its name there.
- "no copy of …": run `prepare.ps1`. "slot … is in use": an app of an earlier run is still open; end that process only.
- WinForms ignores a double click, and a click on a link, while another window covers that point. `[Sb2]::Raise` brings the
  window to the top first; do not work at the screen while upstream's visible part runs.
- Upstream takes a typed remote branch in Checkout only after a real selection in the list (`checkout-remote`).
- The fork's grid reports only visible rows; `Pick` goes down to the row first.

## Adding something

- A window with a menu item or a command line verb: one line in `capture-dialogs.ps1` or `capture-verbs.ps1`, its name in
  `run-all.ps1`, and a line in `report/windows.txt`.
- A use case: an entry in `use-cases.ps1` (`run-all.ps1` picks it up; one with `v` may run hidden for upstream) and a line in
  `report/use-cases.txt`. A window reached by a click inside another one: `window-cases.ps1` and `report/windows.txt`.
- New repositories go into `fixtures.ps1`. `Reset-Live` keeps finished ones in the slot under `wf\tpl` and `av\tpl`; after
  changing a fixture remove its folder there in every slot.

The builder prints "not on the page" for pictures without a description.
