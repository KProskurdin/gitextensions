param([string] $App, [ValidateSet('grid', 'left', 'diff', 'commit', 'viewer')] [string] $Set = 'grid')
. "$PSScriptRoot\common.ps1"; . "$PSScriptRoot\popups.ps1"; Write-Settings $App @{}
if ($Set -eq 'left') { $parents = 'Copy to clipboard', 'Sort by', 'Run script' }
elseif ($Set -ne 'grid') { $parents = @('Copy to clipboard', 'Copy path(s)', 'Copy', 'Ignore', 'Sort by', 'Run script', 'Stage', 'Open with difftool', 'Difftool', 'Show context...', 'Compare', 'Submodule', 'Recent messages', 'Reset file(s) to', 'Sort and group by', 'Diff appearance') }
# A file or group of the Diff tab's list by its text, and a click on it; the list may need a second click to take the focus.
function N([string] $n) { $r = [Sb2]::Rect($w); @($AE::FromHandle($w).FindAll('Descendants', $true_) | ? { (Get-CT $_) -in $(if ($App -eq 'avalonia') { @('Text') } else { @('TreeItem') }) -and (Tidy $_.Current.Name) -like $n -and $_.Current.BoundingRectangle.Y -gt $r[1] + 620 -and $_.Current.BoundingRectangle.X -gt $r[0] + 440 -and $_.Current.BoundingRectangle.X -lt $r[0] + 900 }) | Select-Object -First 1 }
function Pt($e) { for ($i = 0; $i -lt 2; $i++) { $q = $e.Current.BoundingRectangle; [Sbs]::ClickIn((HostWin $e), [int]($q.X + $q.Width * 0.5), [int]($q.Y + $q.Height / 2)); Start-Sleep -Milliseconds 1300 } }
try {
  Reset-Live rich; if ($Set -ne 'commit') { $w = Browse; Start-Sleep 4 }
  if ($Set -eq 'grid') {
    foreach ($r in @(@('head', 7, 'Start the changelog'), @('remote', 8, 'List the team'), @('tag', 9, 'Add a logo and a guide'), @('plain', 10, 'Comment the parser'), @('wd', 5, 'Working directory'), @('index', 6, 'Commit index'), @('stash', 1, 'On master: with untracked'))) {
      $e = GridRow $r[1] $r[2]; if ($e) { ClickEl $e; Start-Sleep -Milliseconds 900; $e = GridRow $r[1] $r[2] }; Ctx "grid-$($r[0])" $e 0.45 }
  }
  if ($Set -eq 'left') {
    foreach ($n in 'bugfix', 'feature', 'origin', 'Tags', 'Stashes') { Open-Node (Node $n) }
    foreach ($r in @(@('branches', 'Branches'), @('master', 'master*'), @('folder', 'bugfix'), @('branch', 'login*'), @('remotes', 'Remotes'), @('remote', 'origin'), @('remotebranch', 'master (1↓*'), @('worktrees', 'Worktrees'), @('wtcurrent', 'demo (master)'), @('wtother', 'demo-export*'), @('tags', 'Tags'), @('tag', 'light-1*'), @('submodules', 'Submodules'), @('submodule', 'lib*(*'), @('stashes', 'Stashes'), @('stash', '@{0}*'))) {
      $e = Node $r[1]; if ($e) { ClickEl (NodeText $e); Start-Sleep -Milliseconds 500; $e = NodeText (Node $r[1]); if ($App -eq "winforms") { [Sb2]::Combo((HostWin $e), 0x20, $true, $false, $false); Start-Sleep -Milliseconds 300 } }; Ctx "left-$($r[0])" $e 0.5; if ($App -eq "winforms" -and $e) { [Sb2]::Combo((HostWin $e), 0x20, $true, $false, $false); Start-Sleep -Milliseconds 300 } }
    Snap 'left-open' $w
  }
  if ($Set -eq 'diff') {
    Mid 'commitinfo' 800 980; Mid 'commitmsg' 560 750
    $e = GridRow 9 'Add a logo and a guide'; ClickEl $e; Start-Sleep 1; Tab 'Diff'; Snap 'ctx-diff-state' $w
    Pt (N 'guide.txt*'); Ctx 'diff-file' (N 'guide.txt*') 0.5; Mid 'diff-viewer' 1300 700
    Pt (N '(*Diff with*'); for ($z = 0; $z -lt 4; $z++) { $m = @(Ctx 'diff-group' (N '(*Diff with*') 0.5); $m; if ("$m" -notmatch 'FAILED') { break }; Start-Sleep 1 }
    $e = GridRow 5 'Working directory'; ClickEl $e; Start-Sleep 2; Snap 'ctx-diff-wd' $w; $f = Node '*README*'; if ($f) { ClickEl (NodeText $f); Start-Sleep 1; Ctx 'diff-wdfile' (NodeText $f) 0.5; Mid 'diff-wdviewer' 1300 700 }
    $f = N 'lib'; if ($f) { Pt $f; Ctx 'diff-wdsub' (N 'lib') 0.5 }
    $e = GridRow 6 'Commit index'; ClickEl $e; Start-Sleep 2; Snap 'ctx-diff-index' $w
    $e = GridRow 7 'Start the changelog'; ClickEl $e; Start-Sleep 1; Tab 'File tree'; Start-Sleep 1; Snap 'ctx-tree-state' $w
    foreach ($r in @(@('folder', 'src*'), @('file', 'README*'), @('sub', 'libs*'))) { $f = @($AE::FromHandle($w).FindAll('Descendants', $true_) | ? { (Get-CT $_) -eq 'TreeItem' -and (Tidy $_.Current.Name) -like $r[1] }) | Select-Object -Last 1; if ($f) { ClickEl (NodeText $f); Start-Sleep 1; if ($App -eq 'winforms') { Start-Sleep -Milliseconds 200 }; Ctx "tree-$($r[0])" (NodeText $f) 0.5 } else { "no $($r[1])" } }
    Mid 'tree-viewer' 1300 700 }
  if ($Set -eq 'commit') { Launch "commit" | Out-Null; $w = Any-Win; $script:main = $w; Start-Sleep 5; [Sbs]::Size($w, 1500, 1000); Start-Sleep 2; Snap 'ctx-commit-state' $w
    foreach ($r in @(@('modified', '*README*'), @('untracked', '*notes*'), @('submodule', '*lib'), @('staged', '*HISTORY*'), @('staged2', '*parser*'))) { $f = Node $r[1]; if ($f) { ClickEl (NodeText $f); Start-Sleep 1; Ctx "commit-$($r[0])" (NodeText $f) 0.5 } else { "no $($r[1])" } }
    Mid 'commit-viewer' 1000 300; Mid 'commit-message' 1000 880 }
  if ($Set -eq 'viewer') {
  if ($App -eq 'winforms') { Mid 'v-info' 800 655; Mid 'v-msg' 500 752 } else { Mid 'v-info' 800 690; Mid 'v-msg' 500 790 }
  Snap 'v-state0' $w
  $e = GridRow 10 'Comment the parser'; ClickEl $e; Start-Sleep 1; Tab 'Diff'; Start-Sleep 1; Snap 'v-state1' $w
  Mid 'v-diff-text' 1000 790; Mid 'v-diff-blank' 1500 790
  $e = GridRow 7 'Start the changelog'; ClickEl $e; Start-Sleep 1; Tab 'File tree'; Start-Sleep 1
  $f = @($AE::FromHandle($w).FindAll('Descendants', $true_) | ? { (Get-CT $_) -eq 'TreeItem' -and (Tidy $_.Current.Name) -eq 'CHANGELOG.md' }) | Select-Object -Last 1; ClickEl (NodeText $f); Start-Sleep 2; Snap 'v-state2' $w
  Mid 'v-tree-text' 920 625; Mid 'v-tree-blank' 1500 800
  foreach ($t in 'GPG', 'Output') { Tab $t; Snap "v-$t" $w }
  }
} catch { "FAILED $_ $($_.ScriptStackTrace)" } finally { Stop-Mine }
