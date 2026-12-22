param([string] $App, [string] $Only = '', [string] $List = 'use-cases.ps1')
# Runs use cases: pictures of every step, the git commands that change something, and the repository afterwards.
. "$PSScriptRoot\common.ps1"; . "$PSScriptRoot\popups.ps1"; Write-Settings $App @{}
$av = $App -eq 'avalonia'
function El($h, [string[]] $types, [scriptblock] $f) { @($AE::FromHandle($h).FindAll('Descendants', $true_) | ? { try { (Get-CT $_) -in $types -and (& $f $_) } catch { $false } }) }
# An edit by its index among the enabled edits: winforms index, avalonia index.
function Fld($h, [int] $wi, [int] $ai, [string] $text) {
  $script:fresh = ""
  $e = (@(El $h @('Edit', 'Document') { param($x) $x.Current.IsEnabled }))[$(if ($av) { $ai } else { $wi })]
  if (-not $e) { throw "no edit $wi/$ai" }
  $v = $null
  if ($e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref] $v) -and -not $v.Current.IsReadOnly) { $v.SetValue($text) }
  else { ClickEl $e; Start-Sleep -Milliseconds 300; $n = HostWin $e; foreach ($c in $text.ToCharArray()) { [Sbs]::PostMessageW($n, 0x102, [IntPtr][int]$c, [IntPtr]1) | Out-Null } }
  Start-Sleep -Milliseconds 700
}
function Tick($h, [string] $name) { $script:fresh = ""; $e = (@(El $h @('CheckBox', 'RadioButton') { param($x) (Tidy $x.Current.Name) -like $name }))[0]; if (-not $e) { throw "no box $name" }; if (-not $av -and $e.Current.NativeWindowHandle) { [Sbs]::PostMessageW([IntPtr]$e.Current.NativeWindowHandle, 0xF5, 0, 0) | Out-Null } else { ClickEl $e 0.05 }; Start-Sleep -Milliseconds 600 }
# A button by its label; the fork shows some labels only as a text in the button, or not at all (then Enter).
function Go0($h, [string] $name, [int] $nth = -1, [switch] $Last) {
  $e = (@(El $h @('Button') { param($x) (Tidy $x.Current.Name) -eq $name }))[$(if ($Last) { -1 } else { 0 })]
  if (-not $e) { $e = (@(El $h @('Text', 'SplitButton', 'MenuItem') { param($x) (Tidy $x.Current.Name) -eq $name }))[-1]; if ($e) { "    ($name only as $(Get-CT $e))" } }
  if (-not $e -and $av -and $nth -ge 0) { $e = (@(El $h @("Button") { param($x) $x.Current.Name -eq "Avalonia.Controls.StackPanel" }))[$nth]; "    ($name has no label for screen readers)" }
  if ($e -and -not $e.Current.IsEnabled) { "    ! $name disabled" }
  if ($e -and -not $av -and $e.Current.NativeWindowHandle) { [Sbs]::PostMessageW([IntPtr]$e.Current.NativeWindowHandle, 0xF5, 0, 0) | Out-Null } elseif ($e) { ClickEl $e } elseif ($av) { "    ($name by Enter)"; [Sb2]::Key($h, 0x0D) } else { throw "no button $name" }
}
function Texts2($h) { (@(foreach ($e in $AE::FromHandle($h).FindAll('Descendants', $true_)) { try { $t = Get-CT $e; $n = Tidy $e.Current.Name; if ($t -in 'Text', 'Button', 'CheckBox', 'RadioButton', 'SplitButton' -and $n -and $n -notmatch '^(Close|Minimize|Maximize|Restore|Avalonia.*)$') { "$t<$n>" } } catch { } }) | Select-Object -Unique -First 30) -join ' ' }
# Watches the windows until nothing changes for $quiet seconds or the app ends; logs each new title.
function Watch([int] $max = 25, [double] $quiet = 4) {
  $end = (Get-Date).AddSeconds($max); $last = Get-Date; $was = ''
  while ((Get-Date) -lt $end) {
    if ($p.HasExited) { '    app ended'; return }
    $now = (Wins $p | % { [Sbs]::Title($_) -replace [regex]::Escape($live), '<live>' -replace '~.*\\live', '<live>' }) -join ' / '
    if ($now -ne $was) { "    [$now]"; $was = $now; $last = Get-Date }
    if (((Get-Date) - $last).TotalSeconds -gt $quiet) { break }
    Start-Sleep -Milliseconds 150
  }
}
$script:shot = 0
function Top($p) { Wins $p | ? { [Sbs]::Enabled($_) -and [Sbs]::Title($_) } | Select-Object -First 1 }
$script:fresh = ""
function See($tag, $win = $null) { $t = if ($win) { $win } else { Top $p }; if ($t) { $script:shot++; $n = "op-$script:op-{0:00}-{1}" -f $script:shot, ($tag -replace "\W+", "-"); To-Primary $t; [Sbs]::Save($t, "$out\$n.png"); $script:fresh = "$t"; "    $tag <$([Sbs]::Title($t))> $(Texts2 $t)".Replace($live, "<live>") } }
function Go($h, [string] $name, [int] $nth = -1, [switch] $Last) { if ($script:fresh -ne "$h") { See "before $name" $h }; $script:fresh = ""; Go0 $h $name $nth -Last:$Last }
function Ans([string] $name) { $t = Top $p; See 'asked'; Go $t $name; Watch 15 3 }
# A row of the commit list by its subject.
function Row([string] $n) { if ($av) { @($AE::FromHandle($w).FindAll('Descendants', $true_) | ? { (Get-CT $_) -eq 'ListItem' -and $_.Current.Name -like "$n*" }) | Select-Object -First 1 } else { for ($i = 0; $i -lt 22; $i++) { $e = GridRow $i $n; if (-not $e) { continue }; $txt = (@($e.FindAll('Descendants', $true_) | % { $_.Current.Name; $q = $null; if ($_.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref] $q)) { $q.Current.Value } }) -join ' '); if ($txt -like "*$n*") { return $e } } } }
# The fork's list only knows its visible rows: go down until the row is there.
function Pick([string] $n) { $e = Row $n; if (-not $e -and $av) { ClickEl (Row 'Comment the parser') 0.45; for ($q = 0; $q -lt 14 -and -not $e; $q++) { [Sb2]::Key($w, 0x28); Start-Sleep -Milliseconds 350; $e = Row $n }; [Sb2]::Key($w, 0x28); [Sb2]::Key($w, 0x28); Start-Sleep -Milliseconds 700; $e = Row $n }; if (-not $e) { throw "no row $n" }; ClickEl $e 0.45; Start-Sleep 1 }
# Right-clicks and follows a menu path.
function CtxDo($e, [string] $path, [double] $fx = 0.45) {
  $before = @([Sb2]::All($p.Id)); if ($av -or (Get-CT $e) -ne 'TreeItem') { RightEl $e $fx 0.5; Start-Sleep -Milliseconds 1100 }
  if (-not @([Sb2]::All($p.Id) | ? { $_ -notin $before })) { $own = HostWin $e; $q = $e.Current.BoundingRectangle; [Sb2]::Combo($own, 0x20, $true, $false, $false); [Sb2]::CtxMenu($own, [int]($q.X + $q.Width * $fx), [int]($q.Y + $q.Height / 2)); Start-Sleep -Milliseconds 1000 }
  $parts = $path -split '>'
  for ($i = 0; $i -lt $parts.Count; $i++) {
    $m = $null
    for ($k = 0; $k -lt 8 -and -not $m; $k++) { foreach ($h in @([Sb2]::All($p.Id) | ? { $_ -notin $before })) { $m = PopItems $h | ? { (Tidy $_.Current.Name) -like $parts[$i] } | Select-Object -First 1; if ($m) { break } }; if (-not $m) { Start-Sleep -Milliseconds 250 } }
    if (-not $m) { throw "no item '$($parts[$i])'" }; if (-not $m.Current.IsEnabled) { throw "disabled: $path" }
    if ($i -lt $parts.Count - 1) { Expand $m | Out-Null; Start-Sleep -Milliseconds 800 } else { ClickEl $m }
  }
  Start-Sleep -Milliseconds 600
}
function GridDo([string] $row, [string] $path) { Pick $row; CtxDo (Row $row) $path; Watch 15 3 }
function File($h, [string] $n) { $script:fresh = ""; $e = (@(El $h @('TreeItem', 'ListItem') { param($x) (Tidy $x.Current.Name) -like $n }))[0]; if (-not $e) { throw "no file $n" }; ClickEl (NodeText $e); Start-Sleep 1 }
function Msg($h, [string] $t) {
  $script:fresh = ""
  if ($av) { $e = (@(El $h @('Edit') { param($x) $x.Current.IsEnabled }))[-1]; $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($t) }
  else { $e = (@(El $h @('Document') { param($x) $true }))[-1]; $n = HostWin $e; ClickEl $e; Start-Sleep -Milliseconds 400; foreach ($c in $t.ToCharArray()) { [Sbs]::PostMessageW($n, 0x102, [IntPtr][int]$c, [IntPtr]1) | Out-Null } }
  Start-Sleep 1
}
# Agrees to a question: upstream's by the id of the native button, the fork's by its last button that is not a refusal.
function Yes([int] $id = 6) {
  $t = Top $p; See 'question'
  if ($av) { $b = @(El $t @('Button') { param($x) $x.Current.Name -and (Tidy $x.Current.Name) -notin 'Cancel', 'No', '?', 'Close', 'Minimize', 'Maximize', 'Restore', 'Help' }); $e = $b | ? { (Tidy $_.Current.Name) -in 'Yes', 'OK' } | Select-Object -First 1; if (-not $e) { $e = $b[-1] }; if ($e) { "    -> $(Tidy $e.Current.Name)"; ClickEl $e } }
  else { [Sbs]::PostMessageW($t, 0x466, [IntPtr]$id, 0) | Out-Null; Start-Sleep -Milliseconds 500; if ((Top $p) -eq $t) { [Sbs]::PostMessageW($t, 0x111, [IntPtr]$id, 0) | Out-Null } }
  Watch 20 4
}
function LeftDo([string[]] $open, [string] $node, [string] $path) { foreach ($o in $open) { Open-Node (Node $o) }; $e = Node $node; if (-not $e) { throw "no node $node" }; ClickEl (NodeText $e); Start-Sleep -Milliseconds 700; CtxDo (NodeText (Node $node)) $path 0.5; Watch 15 3 }
function ConfRow($h) { if ($av) { (@(El $h @('Text') { param($x) (Tidy $x.Current.Name) -eq 'a.txt' }))[0] } else { (@(El $h @('DataItem', 'ListItem', 'Edit', 'Text') { param($x) (Tidy $x.Current.Name) -match 'a\.txt|Row 0' -or ($x.Current.Name -match '^Filename') }))[-1] } }
# A key on the row of the current branch.
function KK($h, [int] $vk, [string] $m) { $r = if ($av) { Row 'Start the changelog' } else { GridRow 7 'x' }; ClickEl $r 0.45; Start-Sleep 1; $t = if ($av) { $h } else { HostWin $r }; [Sb2]::Combo($t, $vk, ($m -match 'C'), ($m -match 'S'), ($m -match 'A')); Start-Sleep 3; See 'after key' $h; Watch 6 2 }
function FK($h, [string] $file, [int] $vk, [string] $m = '', [int] $n = 0) { $e = (@(El $h @('TreeItem', 'ListItem') { param($x) (Tidy $x.Current.Name) -like $file }))[$n]; if (-not $e) { throw "no file $file" }; ClickEl (NodeText $e); Start-Sleep 1; [Sb2]::Combo($(if ($av) { $h } else { HostWin $e }), $vk, ($m -match 'C'), ($m -match 'S'), ($m -match 'A')); Start-Sleep 2; Watch 8 2.5 }
# Helpers of window-cases.ps1.
function Shot([string] $name) { $t = Top $p; if (-not $t -or $t -eq $script:first) { $t = Wins $p | ? { $_ -ne $script:first -and [Sbs]::Title($_) } | Select-Object -First 1 }; if (-not $t) { "    FAILED nothing opened"; return }; Snap "win-$name" $t; "    shot <$([Sbs]::Title($t))>" }
function Hit($h, [string] $like, [string[]] $types = @('Button', 'Hyperlink', 'MenuItem', 'SplitButton', 'Text'), [int] $n = 0) { $e = (@(El $h $types { param($x) (Tidy $x.Current.Name) -like $like }))[$n]; if (-not $e) { throw "nothing like $like" }; ClickEl $e; Start-Sleep -Milliseconds 800 }
function HitLastImage($h) { $e = (@(El $h @('Button') { param($x) $x.Current.Name -eq 'Avalonia.Controls.Image' }))[-1]; if (-not $e) { throw 'no image button' }; ClickEl $e }
function Setting([string] $key, [string] $value) { foreach ($f in "$work\$App-app\GitExtensions.settings", "$work\avalonia-data\GitExtensions.settings") { if (Test-Path $f) { (Get-Content $f -Raw) -replace "(<string>$key</string></key><value><string>)[^<]*", "`${1}$value" | Set-Content $f -Encoding utf8 } } }
function ViewerKeys($h, [int] $vk, [string] $m) { $e = (@(El $h @('Document', 'Edit') { param($x) $x.Current.IsEnabled }))[-1]; $r = [Sb2]::Rect($h); if ($e) { ClickEl $e 0.3 }; Start-Sleep -Milliseconds 500; $t = if ($av -or -not $e) { $h } else { HostWin $e }; [Sb2]::Combo($t, $vk, ($m -match 'C'), ($m -match 'S'), $false); Start-Sleep 2 }
function File2($h, [string] $n) { $e = (@(El $h @('TreeItem', 'ListItem') { param($x) (Tidy $x.Current.Name) -like $n }))[0]; if (-not $e) { throw "no file $n" }; ClickEl (NodeText $e); Start-Sleep 1; $e }
function Dbl($e, [double] $fx = 0.5) { $r = $e.Current.BoundingRectangle; $x = [int]($r.X + $r.Width * $fx); $y = [int]($r.Y + $r.Height / 2); $o = HostWin $e; if ($av) { [Sbs]::ClickIn($o, $x, $y); [Sbs]::ClickIn($o, $x, $y) } else { [Sb2]::Double($o, $x, $y) } }
function AnyOther([string] $name) { $o = [Sb2]::All($p.Id) | ? { $_ -ne $main -and $_ -ne $script:first } | Select-Object -First 1; if (-not $o) { throw 'nothing opened' }; Snap "win-$name" $o; "    shot <$([Sbs]::Title($o))>" }
# The control at a place of a window, in pixels from its corner, and a click there.
function Deep($h, $x, $y) { $r = [Sb2]::Rect($h); [pscustomobject]@{ H = [Sb3]::Deep($h, [int]($r[0] + $x), [int]($r[1] + $y)); X = [int]($r[0] + $x); Y = [int]($r[1] + $y) } }
function PtClick($h, $x, $y) { $d = Deep $h $x $y; [Sbs]::ClickIn($d.H, $d.X, $d.Y); Start-Sleep 1; $d.H }
$ops = [ordered]@{}
. "$PSScriptRoot\$List"
foreach ($k in $ops.Keys) {
  if ($Only -and -not ($Only -split '[, ]' | ? { $k -like $_ })) { continue }
  $o = $ops[$k]; $script:op = $k; $script:shot = 0; $script:fresh = ""; $log = @()
  try {
    Write-Settings $App @{}; Reset-Live $o.f; $env:GIT_EDITOR = $null; $env:GIT_SEQUENCE_EDITOR = $null; if ($o.pre) { $t = $env:GIT_TRACE2_EVENT; $env:GIT_TRACE2_EVENT = $null; Push-Location "$live\demo"; Guard; try { & $o.pre *> $null } finally { Pop-Location; $env:GIT_TRACE2_EVENT = $t } }
    Reset-Trace
    if ($o.v) { Launch $o.v | Out-Null; $h = Any-Win 30; $main = [IntPtr]::Zero; Start-Sleep 3; $h = Top $p; if (-not $h) { $h = Any-Win 3 } } else { $w = Browse; [Sbs]::Size($w, 1800, 2000); $h = $w; Start-Sleep 3 }
    if ($o.m) { Menu $o.m; $h = Wait-Dialog 14; Start-Sleep 1 }
    $log += @(& $o.do $h 2>&1 | % { "$_" })
    $log += @(Watch 12 2.5); if (-not $p.HasExited) { Start-Sleep -Milliseconds 1500 }; $x = @(See "end"); if ($x) { $log += $x }
  } catch { $log += "    FAILED $_ $((($_.ScriptStackTrace) -split "`n")[0])"; try { $log += @(See 'at failure') } catch { } }
  finally { $wr = @(Writes); Stop-Mine }
  @("# $k", 'windows:') + $log + @('git:') + @($wr | % { "    $_" }) + @('state:') + @(Git-State | % { "    $(("$_").Replace($live, '<live>').Replace(($live -replace '\\', '/'), '<live>'))" }) | Set-Content "$out\op-$k.txt"
  "$k : $(($log | ? { $_ -match 'FAILED' }) -join ' ')"
}
