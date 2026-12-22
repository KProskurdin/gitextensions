param([string] $App, [string] $Fixture = 'rich', [string] $Set = 'main', [string] $Only = '')
. "$PSScriptRoot\common.ps1"
Write-Settings $App @{}
$sets = @{ main = [ordered]@{
  submodules='Repository>Manage submodules...'; worktrees='Repository>Manage worktrees...'; exclude='Repository>Edit .git/info/exclude'; attributes='Repository>Edit .gitattributes'; mailmap='Repository>Edit .mailmap'; sparse='Repository>Sparse Working Copy'; lost='Repository>Git maintenance>Recover lost objects...'; gitconfig='Repository>Git maintenance>Edit .git/config'; reposettings='Repository>Repository settings...'
  goto='Navigate>Go to commit...'; filter='View>Advanced filter...'; commit='Commands>Commit...'; undo='Commands>Undo last commit...'; pull='Commands>Pull/Fetch...'; push='Commands>Push...'; stash='Commands>Manage stashes...'; reset='Commands>Reset changes...'; createbranch='Commands>Create branch...'; deletebranch='Commands>Delete branch...'; checkout='Commands>Checkout branch...'; merge='Commands>Merge branches...'; rebase='Commands>Rebase...'; conflicts='Commands>Solve merge conflicts...'; createtag='Commands>Create tag...'; deletetag='Commands>Delete tag...'; cherry='Commands>Cherry pick...'; archive='Commands>Archive revision...'; checkoutrev='Commands>Checkout revision...'; bisect='Commands>Bisect...'; reflog='Commands>Show reflog...'; formatpatch='Commands>Format patch...'; applypatch='Commands>Apply patch...'; viewpatch='Commands>View patch file...' }
  second = [ordered]@{ ghclone='GitHub>Fork/Clone repository...'; ghview='GitHub>View pull requests...'; ghcreate='GitHub>Create pull requests...'; ghupstream='GitHub>Add upstream remote'
  pauto='Plugins>Auto compile submodules'; plocal='Plugins>Create local tracking branches'; pdelete='Plugins>Delete obsolete branches'; plarge='Plugins>Find large files'; pgithub='Plugins>GitHub'; pgource='Plugins>Gource'; pimpact='Plugins>Impact Graph'; pfetch='Plugins>Periodic background fetch'; pproxy='Plugins>Proxy Switcher'; prelease='Plugins>Release Notes Generator'; pstats='Plugins>Statistics'; psettings='Plugins>Plugins settings...'
  log='Tools>Git command log'; changelog='Help>Changelog'; donate='Help>Donate'; about='Help>About'; init='Start>Create new repository...'; open='Start>Open...'; clone='Start>Clone repository...' } }
$list = $sets[$Set]; $w = $null
foreach ($k in $list.Keys) {
  if ($Only -and $k -notin ($Only -split ',')) { continue }
  try {
    if (-not $w -or $p.HasExited) { Stop-Mine; Reset-Live $Fixture; $w = Browse; Start-Sleep 3 }
    Reset-Trace
    Menu $list[$k]
    $h = Wait-Dialog 14; Start-Sleep 2; $h = Top $p; if (-not $h -or $h -eq $main) { $h = Wins $p | ? { $_ -ne $main } | Select-Object -First 1 }
    Snap "dlg-$k" $h 900
    "$k : <$([Sbs]::Title($h))>  open: $((Wins $p | ? { $_ -ne $main } | % { [Sbs]::Title($_) }) -join ' / ')"
    for ($i = 0; $i -lt 4; $i++) { $o = @(Wins $p | ? { $_ -ne $main }); if (-not $o) { break }; $t = Top $p; if (-not $t -or $t -eq $main) { $t = $o[0] }; Close-Win $t; Start-Sleep -Milliseconds 900 }
    if (@(Wins $p | ? { $_ -ne $main })) { "   did not close"; $w = $null }
  } catch { "$k : FAILED $_ open: $((Wins $p | % { [Sbs]::Title($_) }) -join ' / ')"; try { [Sbs]::Save($main, "$out\dlg-$k-none.png") } catch { }; $w = $null }
}
Stop-Mine
