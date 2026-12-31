# Shared driver of the capture scripts: starts one app on a scratch repository with scratch settings, acts through UI Automation
# and window messages (no mouse or keyboard input), and saves a picture and the list of controls of every window.
# The including script has the parameter $App: winforms (upstream) or avalonia (the fork).
$ErrorActionPreference = 'Stop'
if (-not $env:SBS_INST) { $env:SBS_INST = '-s1' }
$repo = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$work = "$env:TEMP\xk-sbs$env:SBS_INST"
$exe = if ($App -eq 'winforms') { 'GitExtensions' } else { 'GitExtensionsXK' }
if (-not (Test-Path "$work\$App-app\$exe.exe")) { throw "no copy of $App in $work; run prepare.ps1" }
$side = if ($App -eq 'winforms') { 'wf' } else { 'av' }
$base = "$work\$side"; $live = "$base\live"; $trace = "$base\trace"
$out = "$(if ($env:SBS_OUT) { $env:SBS_OUT } else { "$repo\artifacts\parity\manual" })\$App"
New-Item -ItemType Directory -Force $base, $out, $trace | Out-Null
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
. "$PSScriptRoot\fixtures.ps1"
if (-not ('Sbs' -as [type])) {
Add-Type -TypeDefinition @'
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices; using System.Text;
public static class Sbs {
  delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr v);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
  [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [StructLayout(LayoutKind.Sequential)] struct RECT { public int L,T,R,B; }
  public static IntPtr[] Windows(int pid) { var l=new List<IntPtr>(); EnumWindows((h,_)=>{ uint p; GetWindowThreadProcessId(h,out p); RECT r; GetWindowRect(h,out r); if(p==pid&&IsWindowVisible(h)&&r.R-r.L>120&&r.B-r.T>60) l.Add(h); return true;},IntPtr.Zero); return l.ToArray(); }
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p); [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref POINT p); [StructLayout(LayoutKind.Sequential)] struct POINT { public int X,Y; }
  // A click by messages on the window the element is in (no real mouse), so nothing waits for a dialog the click opens.
  public static void ClickIn(IntPtr h,int x,int y){ SetThreadDpiAwarenessContext(new IntPtr(-4)); var p=new POINT{X=x,Y=y}; ScreenToClient(h,ref p); IntPtr l=(IntPtr)((p.Y<<16)|(p.X&0xffff)); PostMessageW(h,0x200,IntPtr.Zero,l); System.Threading.Thread.Sleep(120); PostMessageW(h,0x201,(IntPtr)1,l); System.Threading.Thread.Sleep(80); PostMessageW(h,0x202,IntPtr.Zero,l); }
  public static string Title(IntPtr h){ var s=new StringBuilder(500); GetWindowTextW(h,s,500); return s.ToString(); }
  public static bool Enabled(IntPtr h){ return IsWindowEnabled(h); }
  public static void Size(IntPtr h,int w,int t){ SetThreadDpiAwarenessContext(new IntPtr(-4)); SetWindowPos(h,IntPtr.Zero,60,60,w,t,0x14); }
  public static void ToPrimary(IntPtr h){ SetThreadDpiAwarenessContext(new IntPtr(-4)); SetWindowPos(h,IntPtr.Zero,60,60,0,0,0x15); }
  public static void Save(IntPtr h,string f){ SetThreadDpiAwarenessContext(new IntPtr(-4)); RECT r; GetWindowRect(h,out r); using(var b=new Bitmap(r.R-r.L,r.B-r.T,PixelFormat.Format32bppArgb)){ using(var g=Graphics.FromImage(b)){ var dc=g.GetHdc(); PrintWindow(h,dc,2); g.ReleaseHdc(dc);} b.Save(f,ImageFormat.Png);} }
}
'@ -ReferencedAssemblies System.Drawing, System.Drawing.Primitives, System.Drawing.Common, System.Private.Windows.GdiPlus, System.Private.Windows.Core, System.Collections, System.Threading, System.Threading.Thread
}
$AE = [System.Windows.Automation.AutomationElement]

function Write-Settings([string] $app, [hashtable] $extra) {
    $events = 'BeforePull', 'BeforeFetch', 'AfterFetch', 'AfterPull'
    $scripts = '<?xml version="1.0" encoding="utf-16"?><ArrayOfScriptInfo xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">' +
        (($events | ForEach-Object { $i = 9100 } { "<ScriptInfo><Enabled>true</Enabled><Name>$_</Name><Command>git</Command><Arguments>config --add sbs.events $_</Arguments><AddToRevisionGridContextMenu>false</AddToRevisionGridContextMenu><OnEvent>$_</OnEvent><AskConfirmation>false</AskConfirmation><RunInBackground>false</RunInBackground><IsPowerShell>false</IsPowerShell><HotkeyCommandIdentifier>$($i)</HotkeyCommandIdentifier></ScriptInfo>"; $i++ }) -join '') + '</ArrayOfScriptInfo>'
    $s = @{ translation = 'English'; uitheme_v2 = $(if ($env:SBS_THEME) { $env:SBS_THEME } else { 'light' }); uithemeisbuiltin_v2 = 'true'; TelemetryEnabled = 'false'; CheckForUpdates = 'false'; closeprocessdialog = 'true'; pageant = 'C:\Program Files\PuTTY\pageant.exe'; ownScripts = $scripts }; foreach ($k in $extra.Keys) { $s[$k] = $extra[$k] }
    $xml = "<?xml version=`"1.0`" encoding=`"utf-8`"?>`n<dictionary>`n" + (($s.Keys | ForEach-Object { "<item><key><string>$_</string></key><value><string>$([System.Security.SecurityElement]::Escape($s[$_]))</string></value></item>" }) -join "`n") + "`n</dictionary>"
    $f = "$work\$app-app"; Remove-Item "$f\WindowPositions.xml" -ErrorAction SilentlyContinue
    Set-Content "$f\GitExtensions.settings" $xml -Encoding utf8
    if ($app -eq "avalonia") { New-Item -ItemType Directory -Force "$work\avalonia-data" | Out-Null; Remove-Item "$work\avalonia-data\WindowPositions.xml" -ErrorAction SilentlyContinue; Set-Content "$work\avalonia-data\GitExtensions.settings" $xml -Encoding utf8 }
}

function Wins($p) { [Sbs]::Windows($p.Id) }
# The topmost window that takes input (a modal dialog disables the ones below it).
function Top($p) { Wins $p | Where-Object { [Sbs]::Enabled($_) } | Select-Object -First 1 }
function WaitTitle($p, [string] $like, [int] $s = 40) {
    $end = (Get-Date).AddSeconds($s)
    while ((Get-Date) -lt $end) {
        $h = Wins $p | Where-Object { [Sbs]::Title($_) -like $like } | Select-Object -First 1
        if ($h) { return $h }
        if ($p.HasExited) { throw 'app exited' }
        Start-Sleep -Milliseconds 250
    }
    throw "no window '$like'; open: $((Wins $p | ForEach-Object { '<' + [Sbs]::Title($_) + '>' }) -join ', ')"
}
function FindEl([IntPtr] $h, [string] $name, [string] $id) {
    $prop = if ($id) { New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id) } else { New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $name) }
    $AE::FromHandle($h).FindFirst('Descendants', $prop)
}
function Close-Win([IntPtr] $h) { [Sbs]::PostMessageW($h, 0x10, 0, 0) | Out-Null }
function ClickEl($e, [double] $fx = 0.5) {
    $walker = [System.Windows.Automation.TreeWalker]::RawViewWalker
    $n = $e; while ($n -and $n.Current.NativeWindowHandle -eq 0) { $n = $walker.GetParent($n) }
    [Sbs]::Title([IntPtr]::Zero) | Out-Null
    $r = $e.Current.BoundingRectangle
    [Sbs]::ClickIn([IntPtr]$n.Current.NativeWindowHandle, [int]($r.X + $r.Width * $fx), [int]($r.Y + $r.Height / 2))
}

if (-not ('Sb2' -as [type])) {
Add-Type -TypeDefinition @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Text; using System.Threading;
public static class Sb2 {
  delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref POINT p);
  [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr v);
  [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
  [StructLayout(LayoutKind.Sequential)] struct RECT { public int L,T,R,B; }
  [StructLayout(LayoutKind.Sequential)] struct POINT { public int X,Y; }
  public static IntPtr[] All(int pid) { var l=new List<IntPtr>(); EnumWindows((h,_)=>{ uint p; GetWindowThreadProcessId(h,out p); RECT r; GetWindowRect(h,out r); if(p==pid&&IsWindowVisible(h)&&r.R-r.L>20&&r.B-r.T>12&&!Class(h).StartsWith("UAC")) l.Add(h); return true;},IntPtr.Zero); return l.ToArray(); }
  public static string Class(IntPtr h){ var s=new StringBuilder(200); GetClassNameW(h,s,200); return s.ToString(); }
  public static int[] Rect(IntPtr h){ SetThreadDpiAwarenessContext(new IntPtr(-4)); RECT r; GetWindowRect(h,out r); return new[]{r.L,r.T,r.R-r.L,r.B-r.T}; }
  static IntPtr P(IntPtr h,int x,int y){ SetThreadDpiAwarenessContext(new IntPtr(-4)); var p=new POINT{X=x,Y=y}; ScreenToClient(h,ref p); return (IntPtr)((p.Y<<16)|(p.X&0xffff)); }
  public static void Move(IntPtr h,int x,int y){ PostMessageW(h,0x200,IntPtr.Zero,P(h,x,y)); }
  public static void Right(IntPtr h,int x,int y){ var l=P(h,x,y); PostMessageW(h,0x200,IntPtr.Zero,l); Thread.Sleep(80); PostMessageW(h,0x204,(IntPtr)2,l); Thread.Sleep(60); PostMessageW(h,0x205,IntPtr.Zero,l); }
  [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool f);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")] static extern bool GetKeyboardState(byte[] s);
  [DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] s);
  [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h,uint m,IntPtr w,IntPtr l,uint f,uint t,out IntPtr r);
  // Presses a key with modifiers: the modifier state of the target thread is set while the message is handled.
  public static void Combo(IntPtr h,int vk,bool ctrl,bool shift,bool alt){ uint pid; uint t=GetWindowThreadProcessId(h,out pid), me=GetCurrentThreadId(); AttachThreadInput(me,t,true); var s=new byte[256]; GetKeyboardState(s); var o=(byte[])s.Clone(); if(ctrl){s[0x11]=0x80;s[0xA2]=0x80;} if(shift){s[0x10]=0x80;s[0xA0]=0x80;} if(alt){s[0x12]=0x80;s[0xA4]=0x80;} SetKeyboardState(s); IntPtr r; IntPtr l=(IntPtr)(alt?0x20000001:1); PostMessageW(h,alt?0x104u:0x100u,(IntPtr)vk,l); for(int i=0;i<4;i++){Thread.Sleep(40); SendMessageTimeoutW(h,0,IntPtr.Zero,IntPtr.Zero,2,400,out r);} PostMessageW(h,alt?0x105u:0x101u,(IntPtr)vk,(IntPtr)(alt?unchecked((int)0xE0000001):unchecked((int)0xC0000001))); Thread.Sleep(60); SendMessageTimeoutW(h,0,IntPtr.Zero,IntPtr.Zero,2,400,out r); o[0x11]=o[0x10]=o[0x12]=o[0xA2]=o[0xA0]=o[0xA4]=0; SetKeyboardState(o); AttachThreadInput(me,t,false); }
  public static void CtxMenu(IntPtr h,int x,int y){ PostMessageW(h,0x7B,h,x==-1?(IntPtr)(-1):(IntPtr)((y<<16)|(x&0xffff))); }
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f); [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
  // WinForms raises Click and DoubleClick only when its window is the topmost one at the point; this brings it to the top without activating it.
  public static void Raise(IntPtr h){ h=GetAncestor(h,2); SetWindowPos(h,(IntPtr)(-1),0,0,0,0,0x13); SetWindowPos(h,(IntPtr)(-2),0,0,0,0,0x13); Thread.Sleep(150); }
  public static void Double(IntPtr h,int x,int y){ Raise(h); var l=P(h,x,y); PostMessageW(h,0x200,IntPtr.Zero,l); Thread.Sleep(80); PostMessageW(h,0x201,(IntPtr)1,l); PostMessageW(h,0x202,IntPtr.Zero,l); Thread.Sleep(30); PostMessageW(h,0x203,(IntPtr)1,l); PostMessageW(h,0x202,IntPtr.Zero,l); }
  public static void Key(IntPtr h,int vk){ PostMessageW(h,0x100,(IntPtr)vk,(IntPtr)1); Thread.Sleep(30); PostMessageW(h,0x101,(IntPtr)vk,unchecked((IntPtr)(int)0xC0000001)); }
}
'@
}
$CT = [System.Windows.Automation.ControlType]
$true_ = [System.Windows.Automation.Condition]::TrueCondition
function Tidy([string] $s) { ($s -replace '_(?=\S)', '' -replace '&(?=\S)', '' -replace '[\r\n\t ]+', ' ' -replace '[​﻿]', '').Trim() }
function Get-CT($e) { $e.Current.ControlType.ProgrammaticName -replace 'ControlType\.', '' }
# One line per element that says something: type, text, state.
function Dump([IntPtr] $h, [int] $max = 900) {
    $n = 0
    foreach ($e in $AE::FromHandle($h).FindAll('Descendants', $true_)) {
        if (++$n -gt $max) { '...'; break }
        try {
            $c = $e.Current; $t = Get-CT $e; $name = $c.Name
            if ($t -in 'ScrollBar', 'Thumb', 'TitleBar', 'Separator' -or $name -in 'Minimize', 'Maximize', 'Restore', 'Line up', 'Line down', 'Page up', 'Page down', 'Back by small amount', 'Forward by small amount', 'Line Up', 'Line Down', 'Context help') { continue }
            $v = $null; $extra = ''
            if ($t -in 'Edit', 'Document') { if ($e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref] $v)) { $extra += " value='$(Tidy $v.Current.Value)'" } elseif ($e.TryGetCurrentPattern([System.Windows.Automation.TextPattern]::Pattern, [ref] $v)) { $extra += " value='$(Tidy $v.DocumentRange.GetText(600))'" } }
            elseif ($t -eq 'ComboBox') { if ($e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref] $v)) { $extra += " value='$(Tidy $v.Current.Value)'" } elseif ($e.TryGetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern, [ref] $v)) { $extra += " value='$(($v.Current.GetSelection() | % { $_.Current.Name }) -join ',')'" } }
            if ($t -in 'CheckBox', 'Button', 'MenuItem' -and $e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref] $v)) { if ($v.Current.ToggleState -ne 'Off' -or $t -eq 'CheckBox') { $extra += " [$($v.Current.ToggleState)]" } }
            if ($t -in 'RadioButton', 'TabItem', 'ListItem', 'TreeItem', 'DataItem' -and $e.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref] $v) -and $v.Current.IsSelected) { $extra += ' [selected]' }
            if (-not $c.IsEnabled) { $extra += ' [disabled]' }
            if ($c.AcceleratorKey) { $extra += " {$($c.AcceleratorKey)}" }
            $name = Tidy $name
            if (-not $name -and -not $extra -and $t -notin 'CheckBox', 'ComboBox', 'Edit', 'RadioButton') { continue }
            if ($t -in 'Pane', 'Group', 'Custom', 'Window' -and -not $name) { continue }
            "$t '$name'$extra"
        } catch { }
    }
}
function To-Primary([IntPtr] $h) { $r = [Sb2]::Rect($h); if ($r[1] -lt 0 -or $r[0] -lt 0 -or $r[0] -gt 2560) { [Sbs]::ToPrimary($h); Start-Sleep -Milliseconds 700 } }
function Snap([string] $name, [IntPtr] $h, [int] $ms = 600) {
    Start-Sleep -Milliseconds $ms
    To-Primary $h; $f = "$out\$name"; [Sbs]::Save($h, "$f.png")
    @("TITLE: $([Sbs]::Title($h))  SIZE: $(([Sb2]::Rect($h))[2..3] -join 'x')") + @(Dump $h) | Set-Content "$f.txt"
}
function Read-Shared([string] $f) { $s = [IO.File]::Open($f, "Open", "Read", "ReadWrite,Delete"); try { $r = [IO.StreamReader]::new($s); while ($null -ne ($l = $r.ReadLine())) { $l } } finally { $s.Dispose() } }
function Commands {
    foreach ($f in (Get-ChildItem $trace -File | Sort-Object LastWriteTime)) {
        foreach ($l in (Read-Shared $f.FullName)) {
            if ($l -notmatch '"event":"start"') { continue }
            $j = $l | ConvertFrom-Json
            if ($j.sid -match '/') { break }
            [pscustomobject]@{ time = $j.time; cmd = (($j.argv | Select-Object -Skip 1) -join ' ') }
            break
        }
    }
}
function Reset-Trace { Remove-Item "$trace\*" -Force -ErrorAction SilentlyContinue }
# The commands that change something (queries differ for good reasons and would hide the real ones).
$query = '(^| )(status|log|show|rev-parse|rev-list|for-each-ref|show-ref|cat-file|ls-files|ls-tree|diff|diff-tree|diff-index|diff-files|symbolic-ref|name-rev|describe|--version|version|merge-base|check-ignore|check-attr|blame|reflog|var|shortlog|ls-remote|get-url|range-diff|config (-l|--list|--get|--includes|--get-regexp|-z|--null|--local (-l|--list|--includes))|stash list|worktree list|remote -v|remote show|submodule status|help|grep)( |$)'
function Writes { Commands | Sort-Object time | % cmd | ? { $_ -and $_ -notmatch $query -and $_ -notmatch "^(remote|tag --list|config list|branch --format|branch --contains|tag --contains|branch --list|check-ref-format|bisect log|for-each)( |$)|^(branch|tag) .*--(contains|list|format|merged)|^config (list|get|--file)" } | % { $_.Replace($live, '<live>').Replace(($live -replace '\\', '/'), '<live>') } }

function Launch([string] $arguments, [string] $dir = "$live\demo") {
    $env:GITEXTENSIONS_XK_USER_DATA = if ($App -eq 'avalonia') { "$work\avalonia-data" } else { $null }
    $env:GIT_CONFIG_GLOBAL = "$work\gitconfig"; $env:GIT_TRACE2_EVENT = $trace
    $script:p = Start-Process "$work\$App-app\$exe.exe" -ArgumentList $arguments -WorkingDirectory $dir -PassThru
    $script:p
}
# Ends this slot's app and what it started. The shells of the Console tab run from Git's folder and outlive the app; they are known by
# ConEmu's DLL from the slot's copy, which they would keep locked.
function Stop-Mine {
    Get-Process $exe, git, ConEmu*, bash, sh, cmd, powershell, pwsh -ErrorAction SilentlyContinue | ? { $_.Path -like "$work\$App-app\*" -or ($_.Name -in 'bash', 'sh', 'cmd', 'powershell', 'pwsh' -and @(try { $_.Modules.FileName } catch { }) -like "$work\$App-app\*") } | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 700; $env:GIT_TRACE2_EVENT = $null
}
function Any-Win([int] $s = 30) {
    $end = (Get-Date).AddSeconds($s)
    while ((Get-Date) -lt $end) { $h = Wins $p | ? { [Sbs]::Title($_) -or [Sb2]::Class($_) -match 'Avalonia' } | Select-Object -First 1; if ($h) { return $h }; if ($p.HasExited) { return [IntPtr]::Zero }; Start-Sleep -Milliseconds 200 }
    [IntPtr]::Zero
}
function Browse([string] $more = '') {
    Launch "browse `"$live\demo`" $more" | Out-Null
    $w = WaitTitle $p '*Git Extensions*'; $script:main = $w
    Start-Sleep 5; [Sbs]::Size($w, 1800, 1100); Start-Sleep 2
    $w
}
# Finds an element by name over every window of the app (menus are windows of their own).
function Find-Any([string] $name, [string[]] $types, [switch] $like) {
    foreach ($h in [Sb2]::All($p.Id)) {
        $found = $null; try { $found = $AE::FromHandle($h).FindAll('Descendants', $true_) } catch { }
        foreach ($e in $found) {
            try { $n = Tidy $e.Current.Name; if ($(if ($like) { $n -like $name } else { $n -eq $name }) -and (-not $types -or (Get-CT $e) -in $types)) { return $e } } catch { }
        }
    }
}
function Expand($e) { $x = $null; if ($e.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref] $x)) { $x.Expand(); return $true }; if ($App -eq "avalonia") { ClickEl $e; return $true }; $false }
# Opens a menu path from the main menu; the last item is clicked unless -Stay.
function Menu([string] $path, [switch] $Stay) {
    $parts = $path -split '>'
    for ($i = 0; $i -lt $parts.Count; $i++) {
        $e = $null; for ($k = 0; $k -lt 12 -and -not $e; $k++) { $e = Find-Any $parts[$i] @('MenuItem'); if (-not $e) { Start-Sleep -Milliseconds 250 } }
        if (-not $e) { throw "no menu item '$($parts[$i])' of $path" }
        if ($i -lt $parts.Count - 1 -or $Stay) { if (-not (Expand $e)) { ClickEl $e }; Start-Sleep -Milliseconds 700 }
        else {
            if (-not $e.Current.IsEnabled) { throw "menu item $path is disabled" }
            ClickEl $e
        }
    }
}
function Wait-Dialog([int] $s = 15) {
    $end = (Get-Date).AddSeconds($s)
    while ((Get-Date) -lt $end) { $t = Top $p; if ($t -and $t -ne $main -and ([Sbs]::Title($t) -or [Sb2]::Class($t) -match 'Avalonia|#32770')) { Start-Sleep -Milliseconds 900; return (Top $p) }; $o = Wins $p | ? { $_ -ne $main -and [Sbs]::Title($_) } | Select-Object -First 1; if ($o) { Start-Sleep -Milliseconds 900; return $o }; Start-Sleep -Milliseconds 200 }
    throw 'no window opened'
}
function HostWin($e) { $n = $e; $k = [System.Windows.Automation.TreeWalker]::RawViewWalker; while ($n -and $n.Current.NativeWindowHandle -eq 0) { $n = $k.GetParent($n) }; [IntPtr]$n.Current.NativeWindowHandle }
function RightEl($e, [double] $fx = 0.5, [double] $fy = 0.5) { $r = $e.Current.BoundingRectangle; [Sb2]::Right((HostWin $e), [int]($r.X + $r.Width * $fx), [int]($r.Y + $r.Height * $fy)) }
function DoubleEl($e) { $r = $e.Current.BoundingRectangle; [Sb2]::Double((HostWin $e), [int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)) }
