# Menus and lists: finds rows and nodes, opens context menus and drop-downs, saves them with their items and submenus.
function PopItems($h) { $r = $AE::FromHandle($h); $l = @($r.FindAll('Descendants', $true_) | ? { (Get-CT $_) -eq 'MenuItem' }); if ((Get-CT $r) -eq 'MenuItem') { $l = @($r) + $l }; $l }
function Lines($h, [int] $depth, [string] $ind) {
  foreach ($e in (PopItems $h)) {
    try {
      $n = Tidy $e.Current.Name; if (-not $n) { continue }; $v = $null
      $s = "$ind$n"; if (-not $e.Current.IsEnabled) { $s += ' [disabled]' }
      if ($e.Current.AcceleratorKey) { $s += " {$($e.Current.AcceleratorKey)}" }
      $s
      if ($depth -le 0 -or -not $e.Current.IsEnabled) { continue }
      $before = @([Sb2]::All($p.Id)); $exp = $e.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref] $v)
      if ($exp) { $v.Expand(); Start-Sleep -Milliseconds 350 } elseif ($App -eq 'avalonia' -and $parents -contains $n) { ClickEl $e; Start-Sleep -Milliseconds 650 } else { continue }
      foreach ($k in @([Sb2]::All($p.Id) | ? { $_ -notin $before })) { [Sbs]::Save($k, "$out\$script:cur--$($n -replace '\W').png"); Lines $k ($depth - 1) "$ind    " }
      if ($exp) { try { $v.Collapse() } catch { } }; Start-Sleep -Milliseconds 80
    } catch { "$ind! $_" }
  }
}
function Ctx([string] $name, $e, [double] $fx = 0.3, [double] $fy = 0.5, [int] $depth = 1) {
  try {
    if (-not $e) { "$name : no element"; return }
    $script:cur = "ctx-$name"; $own = HostWin $e
    $before = @([Sb2]::All($p.Id)); if ($App -eq "avalonia" -or (Get-CT $e) -ne "TreeItem") { RightEl $e $fx $fy; Start-Sleep -Milliseconds 1100 }
    $new = @([Sb2]::All($p.Id) | ? { $_ -notin $before })
    if (-not $new -and $App -eq "winforms") { $q = $e.Current.BoundingRectangle; [Sb2]::CtxMenu($own, [int]($q.X + $q.Width * $fx), [int]($q.Y + $q.Height * $fy)); Start-Sleep -Milliseconds 900; $new = @([Sb2]::All($p.Id) | ? { $_ -notin $before }) }
    if (-not $new -and $App -eq "winforms") { [Sb2]::CtxMenu($own, -1, -1); Start-Sleep -Milliseconds 900; $new = @([Sb2]::All($p.Id) | ? { $_ -notin $before }) }
    if (-not $new) { RightEl $e $fx $fy; Start-Sleep -Milliseconds 1500; $new = @([Sb2]::All($p.Id) | ? { $_ -notin $before }) }
    if (-not $new) { "no menu" | Set-Content "$out\ctx-$name.txt"; "$name : no menu"; return }
    [Sbs]::Save($new[0], "$out\ctx-$name.png"); $l = @(Lines $new[0] $depth ''); $l | Set-Content "$out\ctx-$name.txt"; "$name : $($l.Count)"
    for ($i = 0; $i -lt 3; $i++) { $still = @([Sb2]::All($p.Id) | ? { $_ -notin $before }); if (-not $still) { break }; [Sb2]::Key($own, 0x1B); Start-Sleep -Milliseconds 300 }
  } catch { "$name FAILED $_" }
}
function Node([string] $n, [int] $skip = 0) { @($AE::FromHandle($w).FindAll('Descendants', $true_) | ? { (Get-CT $_) -in 'TreeItem', 'ListItem' -and (Tidy $_.Current.Name) -like $n }) | Select-Object -Skip $skip -First 1 }
function NodeText($e) { if ($App -ne 'avalonia') { return $e }; $t = $e.FindAll('Descendants', $true_) | ? { (Get-CT $_) -eq 'Text' } | Select-Object -First 1; if ($t) { $t } else { $e } }
function Open-Node($e) { $v = $null; if ($e -and $e.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref] $v)) { try { $v.Expand() } catch { } } elseif ($e) { ClickEl (NodeText $e); Start-Sleep -Milliseconds 300; [Sb2]::Key($w, 0x27) }; Start-Sleep -Milliseconds 600 }
function GridRow([int] $i, [string] $n) { if ($App -eq 'winforms') { FindEl $w "Row $i" } else { @($AE::FromHandle($w).FindAll('Descendants', $true_) | ? { (Get-CT $_) -eq 'ListItem' -and $_.Current.Name -like "$n,*" }) | Select-Object -First 1 } }
function Tab([string] $t) {
  $e = @($AE::FromHandle($w).FindAll('Descendants', $true_) | ? { (Get-CT $_) -eq 'TabItem' }); $i = $e | ? { (Tidy $_.Current.Name) -eq $t } | Select-Object -First 1
  if (-not $i) { $i = $e[@('Commit', 'Diff', 'File tree', 'GPG', 'Console', 'Output').IndexOf($t)] }
  try { $i.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select() } catch { ClickEl $i }; Start-Sleep 2 }
function PtAt([double] $x, [double] $y) { $r = [Sb2]::Rect($w); [pscustomobject]@{ X = $r[0] + $x; Y = $r[1] + $y } }
# Items that have a submenu (the fork does not say so to UI Automation); clicking anything else would run it.
$parents = @('Copy to clipboard', 'Push branch...', 'Rebase current branch on', 'Rename branch...', 'Delete branch...', 'Advanced', 'Compare', 'Navigate', 'View', 'Run script', 'Checkout branch...', 'Merge into current branch...', 'Delete tag...')

if (-not ('Sb3' -as [type])) { Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class Sb3 { [StructLayout(LayoutKind.Sequential)] struct P { public int X,Y; }
 [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPointEx(IntPtr h,P p,uint f); [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h,ref P p);
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr v);
 public static IntPtr Deep(IntPtr h,int x,int y){ SetThreadDpiAwarenessContext(new IntPtr(-4)); while(true){ var p=new P{X=x,Y=y}; ScreenToClient(h,ref p); var c=ChildWindowFromPointEx(h,p,5); if(c==IntPtr.Zero||c==h) return h; h=c; } } }
'@ }
# The menu among the new windows; a tooltip opens as a window too, and one Esc too many would close the main window.
function Opened-Menu($new) { foreach ($q in $new) { if (@(PopItems $q)) { return $q } }; $new[0] }
function Mid([string] $name, [double] $x, [double] $y) { # right-click at a place of the main window, given in pixels from its corner
  $before = @([Sb2]::All($p.Id)); $r = [Sb2]::Rect($w); $h = [Sb3]::Deep($w, [int]($r[0] + $x), [int]($r[1] + $y)); [Sb2]::Right($h, [int]($r[0] + $x), [int]($r[1] + $y)); Start-Sleep -Milliseconds 1200
  $new = @([Sb2]::All($p.Id) | ? { $_ -notin $before }); if (-not $new) { 'no menu' | Set-Content "$out\ctx-$name.txt"; "$name : no menu"; return }
  $menu = Opened-Menu $new; $script:cur = "ctx-$name"; [Sbs]::Save($menu, "$out\ctx-$name.png"); $l = @(Lines $menu 1 ''); $l | Set-Content "$out\ctx-$name.txt"; "$name : $($l.Count)"
  for ($i = 0; $i -lt 3; $i++) { if ($menu -notin [Sb2]::All($p.Id)) { break }; [Sb2]::Key($h, 0x1B); Start-Sleep -Milliseconds 300 } }
function Drop([string] $name, [double] $x, [double] $y) { # clicks the arrow of a toolbar button
  $r = [Sb2]::Rect($w); $h = [Sb3]::Deep($w, [int]($r[0] + $x), [int]($r[1] + $y)); for ($t = 0; $t -lt 2; $t++) { $before = @([Sb2]::All($p.Id)); [Sbs]::ClickIn($h, [int]($r[0] + $x), [int]($r[1] + $y)); Start-Sleep -Milliseconds 1500; $new = @([Sb2]::All($p.Id) | ? { $_ -notin $before }); if ($new) { break } } # upstream sometimes ignores the first click after another menu
  if (-not $new) { 'no menu' | Set-Content "$out\drop-$name.txt"; "$name : no menu"; return }
  $menu = Opened-Menu $new; $script:cur = "drop-$name"; [Sbs]::Save($menu, "$out\drop-$name.png"); $l = @(Lines $menu 1 ''); $l | Set-Content "$out\drop-$name.txt"; "$name : $($l.Count)"
  for ($i = 0; $i -lt 3; $i++) { if ($menu -notin [Sb2]::All($p.Id)) { break }; [Sb2]::Key($h, 0x1B); Start-Sleep -Milliseconds 400 } }
