param([string] $App, [string] $Only = '')
. "$PSScriptRoot\common.ps1"
$verbs = [ordered]@{
  about='about'; addfiles='addfiles'; applypatch='applypatch'; blame='blame src/Parser.cs'; branch='branch'; checkout='checkout'; checkoutrevision='checkoutrevision'; cherry='cherry'; cleanup='cleanup'; clone='clone'; commit='commit'; compare='compare master~2 master'; compare1='compare'; fileeditor='fileeditor notes.txt'; filehistory='filehistory src/Parser.cs'; blamehistory='blamehistory src/Parser.cs'; formatpatch='formatpatch'; gitignore='gitignore'; init='init'; merge='merge'; mergeconflicts='mergeconflicts'; openrepo="openrepo"; pull='pull'; pullrebase='pull --rebase'; push='push'; rebase='rebase'; remotes='remotes'; reset='reset'; revertfile='revert README.md'; searchfile='searchfile'; settings='settings'; stash='stash'; tag='tag'; viewdiff='viewdiff'; viewpatch="viewpatch ..\patches\0001-Export-to-CSV.patch"; help='help'; nonsense='nonsense' }
Write-Settings $App @{}
foreach ($v in $verbs.Keys) {
  if ($Only -and $v -notin ($Only -split ',')) { continue }
  try {
    Reset-Live 'rich'; Reset-Trace
    Launch $verbs[$v] | Out-Null
    $h = Any-Win 30
    if ($h -eq [IntPtr]::Zero) { "$v : no window, exited=$($p.HasExited)"; "no window" | Set-Content "$out\verb-$v.txt"; continue }
    Start-Sleep 4; $h = Top $p; if (-not $h) { $h = Any-Win 2 }
    Snap "verb-$v" $h
    $n = 0; foreach ($o in (Wins $p | ? { $_ -ne $h })) { $n++; Snap "verb-$v-behind$n" $o 0 }
    "$v : $([Sbs]::Title($h))"
    @(Writes) | Set-Content "$out\verb-$v.git"
  } catch { "$v : FAILED $_ $($_.ScriptStackTrace)" } finally { Stop-Mine }
}
