param([string] $Out, [ValidateSet('fork', 'upstream', 'upstream-visible')] [string] $Part, [ValidateSet('light', 'dark')] [string] $Theme = 'light', [string] $Match = '', [switch] $ListOnly)
# The complete set of captures. 'fork' and 'upstream' run on hidden desktops and may run at the same time (they use different
# folders of the same slots); 'upstream-visible' shows its windows on the screen. -Match keeps only the jobs like a regex.
$ErrorActionPreference = 'Stop'
$ops = [ordered]@{}; . "$PSScriptRoot\use-cases.ps1"; $use = $ops
$ops = [ordered]@{}; . "$PSScriptRoot\window-cases.ps1"; $windows = $ops
function Split-Jobs([string] $script, [string[]] $names, [int] $size) { for ($i = 0; $i -lt $names.Count; $i += $size) { "$script -Only '$($names[$i..[Math]::Min($i + $size - 1, $names.Count - 1)] -join ',')'" } }
$verbs = 'about,addfiles,applypatch,blame,branch,checkout,checkoutrevision,cherry,cleanup,clone,commit,compare,compare1,fileeditor,formatpatch,gitignore,init,merge,mergeconflicts,pull,pullrebase,push,rebase,remotes,reset,revertfile,searchfile,settings,stash,tag,viewdiff,viewpatch,help,nonsense' -split ','
$verbsMain = 'filehistory', 'blamehistory', 'openrepo'
$dialogs = 'applypatch,archive,attributes,bisect,checkout,checkoutrev,cherry,commit,conflicts,createbranch,createtag,deletebranch,deletetag,exclude,filter,formatpatch,gitconfig,goto,lost,mailmap,merge,pull,push,rebase,reflog,reposettings,reset,sparse,stash,submodules,viewpatch,worktrees' -split ','
$second = 'changelog,log,pauto,pdelete,pfetch,pgithub,pimpact,plocal,prelease,psettings,pstats' -split ','
$secondMain = 'about,clone,donate,init,open,plarge,pgource,pproxy,ghclone,ghview,ghcreate,ghupstream' -split ','
$hidden = @(Split-Jobs 'capture-verbs.ps1|' $verbs 8) + @(Split-Jobs 'capture-dialogs.ps1|-Set main' $dialogs 8) + @(Split-Jobs 'capture-dialogs.ps1|-Set second' $second 6)
$shown = @(Split-Jobs 'capture-verbs.ps1|' $verbsMain 3) + "capture-dialogs.ps1|-Set main -Only 'undo'" + @(Split-Jobs 'capture-dialogs.ps1|-Set second' $secondMain 4)
$settings = for ($i = 0; $i -lt 46; $i += 9) { "capture-settings.ps1|-From $i -To $($i + 8)" }
$settingsVisible = 'capture-settings.ps1|' # one job: two settings windows of upstream at once disturb each other
$main = 'capture-main.ps1|', 'capture-menus.ps1|'
$light = @('grid', 'left', 'diff', 'commit', 'viewer' | ForEach-Object { "capture-context-menus.ps1|-Set $_" }) + 'capture-dropdowns.ps1|-Set main' + 'capture-dropdowns.ps1|-Set commit' +
  @(Split-Jobs 'capture-states.ps1|' ('merging,rebasing,picking,reverting,patching,bisecting,detached,empty,emptydirty,bare,deleted,gone,worktrees,submerge,norepo' -split ',') 5)
$commitStates = 'capture-states.ps1|-Window commit'
# A use case that starts at the command line opens its window directly, and upstream can do that on a hidden desktop.
$direct = @($use.Keys | Where-Object { $use[$_].v -and $use[$_].v -ne 'browse' }); $fromMain = @($use.Keys | Where-Object { $_ -notin $direct })
$cases = @(Split-Jobs 'capture-use-cases.ps1|' $direct 6); $casesMain = @(Split-Jobs 'capture-use-cases.ps1|' $fromMain 5); $casesWindow = @(Split-Jobs 'capture-use-cases.ps1|-List window-cases.ps1' @($windows.Keys) 4)
$jobs = switch ($Part) {
  'fork' { $hidden + $shown + $settings + $main + $commitStates; if ($Theme -eq 'light') { $light + $cases + $casesMain + $casesWindow } }
  'upstream' { $hidden + $commitStates; if ($Theme -eq 'light') { $cases } }
  'upstream-visible' { $shown + $settingsVisible + $main; if ($Theme -eq 'light') { $light + $casesMain + $casesWindow } }
  default { throw 'give -Part' }
}
$jobs = @($jobs | Where-Object { $_ -match $Match }); if ($ListOnly) { return $jobs }
if (-not $Out) { throw 'give the output folder with -Out' }
if ($Theme -eq 'dark') { $Out = "$Out\dark" }
# The user's own settings must be the same afterwards.
function Get-UserState {
  Get-ChildItem "$env:APPDATA\GitExtensions", "$env:APPDATA\GitExtensionsXK" -Recurse -File -Filter '*.settings' -ErrorAction SilentlyContinue | Get-FileHash | ForEach-Object { "$($_.Hash) $($_.Path)" }
  (Get-FileHash "$HOME\.gitconfig" -ErrorAction SilentlyContinue).Hash
  reg query 'HKCU\Software\GitExtensions' /s 2>$null
  reg query 'HKCU\Software\GitExtensionsXK' /s 2>$null
}
$before = @(Get-UserState)
$how = @{ 'fork' = @{ App = 'avalonia'; Slots = 5; First = 1 }; 'upstream' = @{ App = 'winforms'; Slots = 3; First = 1 }; 'upstream-visible' = @{ App = 'winforms'; Slots = 2; First = 6; Visible = $true } }[$Part]
& "$PSScriptRoot\run-jobs.ps1" @how -Jobs $jobs -Out $Out -Theme $Theme
if (Compare-Object ($before + '') (@(Get-UserState) + '')) { "WARNING: the user's own Git Extensions settings, registry key or .gitconfig changed during the run" } else { "the user's own settings are unchanged" }
