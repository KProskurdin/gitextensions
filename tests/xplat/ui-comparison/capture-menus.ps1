param([string] $App, [string] $Fixture = 'rich', [string] $Tag = '')
. "$PSScriptRoot\common.ps1"
Write-Settings $App @{}
function MenuLines($roots, [int] $depth, [string] $indent) {
  # lists the items of the newest popup; expands submenus
  foreach ($e in $roots) {
    try {
      $n = Tidy $e.Current.Name; $t = Get-CT $e; $v = $null
      if ($t -eq 'Separator' -or (-not $n)) { continue }
      $s = "$indent$n"; if (-not $e.Current.IsEnabled) { $s += ' [disabled]' }
      if ($e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref] $v) -and $v.Current.ToggleState -eq 'On') { $s += ' [on]' }
      if ($e.Current.AcceleratorKey) { $s += " {$($e.Current.AcceleratorKey)}" }
      $s
      $exp = $e.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref] $v)
      if ($depth -gt 0 -and $e.Current.IsEnabled -and ($exp -or $App -eq "avalonia")) {
        $before = @([Sb2]::All($p.Id)); if ($exp) { $v.Expand(); Start-Sleep -Milliseconds 450 } else { if ($n -notin "Favorite repositories","Recent repositories","Git maintenance","PuTTY","Toolbars") { continue }; ClickEl $e; Start-Sleep -Milliseconds 900 }
        $new = @([Sb2]::All($p.Id) | ? { $_ -notin $before })
        foreach ($h in $new) { MenuLines (PopupItems $h) ($depth - 1) "$indent    " }
        if ($exp) { try { $v.Collapse() } catch { } }; Start-Sleep -Milliseconds 120
      }
    } catch { "$indent! $_" }
  }
}
function PopupItems($h) { @($AE::FromHandle($h).FindAll("Descendants", $true_) | ? { (Get-CT $_) -eq "MenuItem" }) }
try {
  Reset-Live $Fixture; $w = Browse; Start-Sleep 3
  Snap "browse$Tag" $w
  $bar = @($AE::FromHandle($w).FindAll('Descendants', $true_) | ? { (Get-CT $_) -eq 'MenuItem' -and $_.Current.BoundingRectangle.Y -lt ([Sb2]::Rect($w))[1] + 110 -and $_.Current.BoundingRectangle.Height -gt 0 } | % { Tidy $_.Current.Name } | Select-Object -Unique)
  "bar: $($bar -join ' | ')"
  foreach ($m in $bar) {
    if (-not $m -or $m -in 'System', 'Restore', 'Move', 'Size', 'Minimize', 'Maximize', 'Close') { continue }
    $before = @([Sb2]::All($p.Id))
    $e = Find-Any $m @('MenuItem'); if (-not $e) { "no $m"; continue }
    [void](Expand $e); Start-Sleep -Milliseconds 900
    $new = @([Sb2]::All($p.Id) | ? { $_ -notin $before })
    $lines = @("MENU $m"); foreach ($h in $new) { [Sbs]::Save($h, "$out\menu$Tag-$($m -replace '\W').png"); $lines += @(MenuLines (PopupItems $h) 1 '') }
    $lines | Set-Content "$out\menu$Tag-$($m -replace '\W').txt"; "$m : $($lines.Count - 1) lines"
    $e = Find-Any $m @('MenuItem'); try { $e.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse() } catch { }
    [Sb2]::Key($w, 0x1B); Start-Sleep -Milliseconds 400
  }
} catch { "FAILED $_ $($_.ScriptStackTrace)" } finally { Stop-Mine }
