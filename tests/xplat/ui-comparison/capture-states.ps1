param([string] $App, [string] $Only = '', [ValidateSet('main', 'commit')] [string] $Window = 'main')
# The main window (and the start page) or the commit window in every situation of a repository.
. "$PSScriptRoot\common.ps1"; Write-Settings $App @{}
$list = if ($Window -eq 'main') { 'merging', 'rebasing', 'picking', 'reverting', 'patching', 'bisecting', 'detached', 'empty', 'emptydirty', 'bare', 'deleted', 'gone', 'worktrees', 'submerge', 'norepo' } else { 'merging', 'detached', 'empty', 'emptydirty', 'clean', 'deleted' }
foreach ($f in $list) {
  if ($Only -and $f -notin ($Only -split ',')) { continue }
  try {
    Reset-Live $f
    if ($Window -eq 'commit') { Launch 'commit' | Out-Null; $w = Any-Win 30; Start-Sleep 4; $w = Top $p; Snap "commit-state-$f" $w }
    elseif ($f -eq 'norepo') { Launch 'browse' $live | Out-Null; $w = Any-Win 30; $script:main = $w; Start-Sleep 5; [Sbs]::Size($w, 1800, 1100); Start-Sleep 2; Snap 'main-state-startpage' $w }
    else { $w = Browse; Start-Sleep 3; Snap "main-state-$f" $w }
    "$f ok"
  } catch { "$f FAILED $_" } finally { Stop-Mine }
}
