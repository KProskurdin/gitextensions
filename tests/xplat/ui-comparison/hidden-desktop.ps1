param([string] $Desk = 'sbsdesk', [string] $Script, [string] $Log, [int] $TimeoutSeconds = 570)
# Runs a script on its own Windows desktop, so its windows are neither seen nor touched by the person at the screen.
Add-Type -TypeDefinition @"
using System; using System.Runtime.InteropServices; using System.Text;
public static class Desk {
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktopW(string n, IntPtr d, IntPtr m, uint f, uint a, IntPtr s);
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct SI { public int cb; public string r, desktop, title; public int x,y,xs,ys,xc,yc,fa,flags; public short sw, cbr2; public IntPtr lpr2, i, o, e; }
  [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p, t; public int pid, tid; }
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcessW(string a, StringBuilder c, IntPtr pa, IntPtr ta, bool inh, uint f, IntPtr env, string dir, ref SI si, out PI pi);
  public static int Run(string desk, string cmd, string dir) { IntPtr d = CreateDesktopW(desk, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero); if (d == IntPtr.Zero) throw new Exception("desktop " + Marshal.GetLastWin32Error()); var si = new SI(); si.cb = Marshal.SizeOf(si); si.desktop = "winsta0\\" + desk; PI pi; if (!CreateProcessW(null, new StringBuilder(cmd), IntPtr.Zero, IntPtr.Zero, false, 0x08000000, IntPtr.Zero, dir, ref si, out pi)) throw new Exception("process " + Marshal.GetLastWin32Error()); return pi.pid; }
}
"@
$id = [Desk]::Run($Desk, "pwsh.exe -NoProfile -ExecutionPolicy Bypass -Command `"& { $Script } *> '$Log'`"", $PSScriptRoot)
$p = Get-Process -Id $id -ErrorAction SilentlyContinue
if ($p -and -not $p.WaitForExit($TimeoutSeconds * 1000)) { "still running: $id, stopped"; Stop-Process -Id $id -Force } else { "done" }

