param([string] $App, [int] $From = 0, [int] $To = 999)
. "$PSScriptRoot\common.ps1"; Write-Settings $App @{}
function Items($w) { for ($q = 0; $q -lt 5; $q++) { try { return @($AE::FromHandle($w).FindAll('Descendants', $true_) | ? { (Get-CT $_) -eq 'TreeItem' }) } catch { Start-Sleep 1 } } }
function TName($e) { $n = Tidy $e.Current.Name; if (-not $n -or $n -match '^(Avalonia|GitExt)') { $t = $e.FindAll('Descendants', $true_) | ? { (Get-CT $_) -eq 'Text' } | Select-Object -First 1; if ($t) { $n = Tidy $t.Current.Name } }; $n }
try {
  Reset-Live small; $w = Browse; Start-Sleep 3; Menu 'Tools>Settings...'; $h = Wait-Dialog 20; Start-Sleep 4; for ($q = 0; $q -lt 40 -and @(Items $h).Count -lt 6; $q++) { Start-Sleep 1 }
  if ($App -eq "avalonia") { for ($i = 0; $i -lt 60; $i++) { $it = Items $h; if ($i -ge $it.Count) { break }; $v = $null; $e = $it[$i]; if ($e.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern, [ref] $v)) { $v.ScrollIntoView() }; $t = $e.FindAll("Descendants", $true_) | ? { (Get-CT $_) -eq "Text" } | Select-Object -First 1; if ($t) { ClickEl $t } else { ClickEl $e }; Start-Sleep -Milliseconds 120; [Sb2]::Key($h, 0x27); Start-Sleep -Milliseconds 80 } }
  else { for ($r = 0; $r -lt 4; $r++) { foreach ($e in (Items $h)) { $v = $null; if ($e.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref] $v) -and $v.Current.ExpandCollapseState -eq "Collapsed") { $v.Expand() } }; Start-Sleep -Milliseconds 300 } }
  $names = @(Items $h | % { TName $_ }); if (-not $names) { throw 'the tree of pages is empty' }; "tree: $($names -join ' | ')"
  $seen = @{}
  for ($i = 0; $i -lt $names.Count; $i++) {
    try { $e = (Items $h)[$i]; $n = TName $e; $k = $n; if ($seen[$k]) { $k = "$n-2" }; $seen[$n] = 1; if ($i -lt $From -or $i -gt $To) { continue }
      $e.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 900
      Snap "set-$($k -replace '[^\w-]')" $h 300 } catch { "$i $n : $_" }
  }
} catch { "FAILED $_ $($_.ScriptStackTrace)" } finally { Stop-Mine }
