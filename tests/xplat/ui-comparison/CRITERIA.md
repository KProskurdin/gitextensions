# Criteria of the UI comparison

The goal is a fork as close to upstream as possible. Upstream is right unless what it does is a defect.

## What counts as different

| Compared | Must match |
|---|---|
| Window | title, icon, size within 2 pixels, resizable or not, minimum size, which buttons close it |
| Layout | every control present, same order and grouping; rows within a few pixels, same column widths |
| Texts | wording, capitals, punctuation, access keys, tooltips; nothing cut off that upstream shows |
| Menus | items, order, separators, icons, shortcuts, ticks, disabled items, submenus; on every kind of row |
| State | defaults, ticks, enabled and disabled, selected row, focus at opening, default and cancel button |
| Look | icons, fonts, colors of selection, links, disabled texts and warnings; in the light and the dark theme |
| Questions | same question at the same moment, same choices, same default; no question upstream does not ask |
| Errors | same message for the same mistake; no error box where upstream shows none |
| Git | the same commands that change something, with the same arguments |
| Result | the same branches, commits, index, files, stashes and configuration afterwards |

Queries (`status`, `log`, `config --get` …) may differ and are filtered out.

## Verdicts

- **same**: nothing a user would notice; a few pixels are fine.
- **small**: visible when looking for it, without effect on use.
- **diff**: other behavior, text, item, order, state or result, or a clearly other look.
- **kept**: different on purpose, with the reason. Only for an upstream defect, a size the OS chooses, or a decision in
  `docs/xplat/PLAN.md`. Tell the user about each new one.
- **na**: cannot be compared, with the reason.

## Evidence

- Check a difference before writing it down. If the script may have caused it, retake it alone; if it stays, it is real. "The
  first menu item is marked because of the mouse" was once written into a report and was a focus bug of the fork.
- A half-loaded window or an empty list is usually a busy machine: retake it with nothing else running.
- The color of a selected row depends on whether its list has the focus. Compare the focus first.
- Open context menus on the same row, and drop-downs in the same repository, in both apps.
- "Different picture area" in the report also counts moved pixels; it helps to choose what to look at and is no verdict.
- State where a result comes from (OS, scaling, commits) and what was not run.

## Known kept differences

Told to the user in December 2026, who has not decided on them one by one. Look at each again when upstream changes the window.

- No telemetry and no update check, so their menu items and settings are missing. The Plugin Manager exists only in the fork.
- Dark theme: links, disabled texts and code colors stay readable, and message boxes, tables and tab pages have no white parts.
- Texts upstream cuts off are whole: About, Reflog, Archive, Blame viewer, which moves the controls after them.
- Apply patch: buttons without a use are disabled. Sparse working copy follows the screen's scaling.
- The bar for a running merge or rebase has its designed height; WinForms scales it twice at 150 %.
- File history: the left panel's button is not shown pressed while there is no such panel.
- Revert of a merge shows both parents, 6 pixels taller. The window for renaming a file has an icon.
- Menus are as wide as their texts; the "nothing to commit" question has another width.
- A stash message has no leading space, so the use cases that stash differ in "Repository afterwards".
- Staging passes the file names to `git update-index` with `-z`, so names with quotes work; upstream passes them by line.
