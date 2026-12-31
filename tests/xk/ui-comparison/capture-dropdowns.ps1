param([string] $App, [ValidateSet('main', 'commit')] [string] $Set = 'main')
# The drop-downs of the toolbars. Upstream's toolbar items have no names for UI Automation, so its arrows are found by their
# place at 150 % scaling; the fork's by the names of its buttons.
. "$PSScriptRoot\common.ps1"; . "$PSScriptRoot\popups.ps1"; Write-Settings $App @{}
$parents = 'Toolbar', 'Conventional Commits', 'Set default Pull button action'
$places = @{
  main = [ordered]@{ layout = 173, 103; sub = 224, 103; wt = 269, 103; repo = 373, 103; branch = 485, 103; pull = 535, 103; stash = 793, 103; shell = 878, 103; filter = 967, 103; scope = 1153, 103; btype = 1434, 103 }
  commit = [ordered]@{ message = 1076, 682; templates = 1276, 682; options = 1866, 682; tree = 99, 71; gear = 252, 71; filter = 591, 107 } }
$names = @{ layout = 'CommitInfoPositionButton'; sub = 'SubmodulesButton'; wt = 'WorktreesButton'; repo = 'WorkingDirButton'; branch = 'BranchSelectButton'; pull = 'PullButton'; stash = 'StashToolButton'; shell = 'TerminalButton'; filter = 'AdvancedFilterButton'; scope = 'ShowBranchesButton'; btype = 'BranchTypeButton'
  message = 'CommitMessageMenuButton'; templates = 'CommitTemplatesButton'; options = 'OptionsButton'; tree = 'UnstagedAsTreeButton'; gear = 'UnstagedSettingsButton' }
$arrow = 6 # pixels from the right edge of a button to its arrow
try {
  Reset-Live rich
  if ($Set -eq 'main') { $w = Browse; Start-Sleep 5 }
  else { Launch 'commit' | Out-Null; $w = Any-Win; $script:main = $w; Start-Sleep 5; [Sbs]::Size($w, 1900, 1000); Start-Sleep 2; Snap 'drop-commit-state' $w }
  foreach ($k in $places[$Set].Keys) {
    $x, $y = $places[$Set][$k]
    if ($App -eq 'avalonia' -and $names[$k] -and "$Set $k" -ne 'commit filter') {
      $e = FindEl $w '' $names[$k]; if (-not $e) { "$k : no element $($names[$k])"; continue }
      $q = $e.Current.BoundingRectangle; $r = [Sb2]::Rect($w); $x = $q.Right - $arrow - $r[0]; $y = $q.Y + $q.Height / 2 - $r[1]
    }
    Drop "$(if ($Set -eq 'commit') { 'c-' })$k" $x $y
  }
  if ($Set -eq 'main') { [Sbs]::Size($w, 2400, 1100); Start-Sleep 2; Snap 'drop-wide' $w }
} catch { "FAILED $_ $($_.ScriptStackTrace)" } finally { Stop-Mine }
