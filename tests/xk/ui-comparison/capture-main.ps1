param([string] $App, [string] $Fixture = 'rich', [string] $Tag = 'rich')
. "$PSScriptRoot\common.ps1"; Write-Settings $App @{}
try { Reset-Live $Fixture; $w = Browse; Start-Sleep 5; Snap "main-$Tag-commit" $w
  foreach ($t in 'Diff', 'File tree', 'GPG', 'Console', 'Output') {
    $e = @($AE::FromHandle($w).FindAll('Descendants', $true_) | ? { (Get-CT $_) -eq 'TabItem' }); $i = $e | ? { (Tidy $_.Current.Name) -eq $t } | Select-Object -First 1
    if (-not $i) { $ix = @('Commit', 'Diff', 'File tree', 'GPG', 'Console', 'Output').IndexOf($t); $i = $e[$ix] }
    if ($i) { try { $i.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select() } catch { ClickEl $i }; Start-Sleep 2; Snap "main-$Tag-$($t -replace ' ')" $w; "$t ok" } else { "no tab $t" } }
} catch { "FAILED $_ $($_.ScriptStackTrace)" } finally { Stop-Mine }
