param([ValidateSet('winforms', 'avalonia')] [string] $App, [string[]] $Jobs, [string] $Out, [int] $Slots = 4, [int] $First = 1, [switch] $Visible, [int] $Timeout = 3000, [ValidateSet('light', 'dark')] [string] $Theme = 'light')
# Runs capture jobs ('script.ps1|arguments') of one app at the same time, each in a free slot, and lists what failed.
# Jobs run on hidden desktops unless -Visible is given; upstream's main window, settings and message boxes need the visible one.
if (-not $Out) { throw 'give the output folder with -Out' }
$Out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out); $logDir = "$Out\logs"; New-Item -ItemType Directory -Force "$Out\$App", $logDir | Out-Null
$env:SBS_OUT = $Out; $env:SBS_THEME = $Theme
$bad = 'FAILED|did not close|no window|no element|no menu$|TIMEOUT|no tab|is not recognized|Exception|cannot be found'
$queue = [Collections.Generic.Queue[string]]::new(); foreach ($j in $Jobs) { $queue.Enqueue($j) }
$running = @(); $logs = @(); $end = (Get-Date).AddSeconds($Timeout)
while ($queue.Count -or $running) {
  foreach ($r in @($running | Where-Object { $_.p.HasExited })) { '{0,4}s {1} {2}' -f [int]((Get-Date) - $r.t).TotalSeconds, $App, $r.j; $running = @($running | Where-Object { $_ -ne $r }) }
  for ($s = $First; $s -lt $First + $Slots; $s++) {
    if (-not $queue.Count -or ($running | Where-Object { $_.s -eq $s })) { continue }
    $j = $queue.Dequeue(); $file, $arguments = $j -split '\|', 2
    $key = "$App-$($j -replace '[^\w]+', '_')"; if ($key.Length -gt 110) { $key = $key.Substring(0, 90) + '_' + [Math]::Abs($key.GetHashCode()) }
    $log = "$logDir\$key.log"; $logs += $log; $env:SBS_INST = "-s$s"
    $x = if ($Visible) { Start-Process pwsh -PassThru -WindowStyle Hidden -ArgumentList '-NoProfile', '-Command', "`"& { & '$PSScriptRoot\$file' -App $App $arguments } *> '$log'`"" }
      else { Start-Process pwsh -PassThru -WindowStyle Hidden -ArgumentList '-NoProfile', '-File', "`"$PSScriptRoot\hidden-desktop.ps1`"", '-Desk', "sbs$App$s", '-Log', "`"$log`"", '-TimeoutSeconds', $Timeout, '-Script', "`"& '$PSScriptRoot\$file' -App $App $arguments`"" }
    $running += [pscustomobject]@{ p = $x; s = $s; j = $j; t = Get-Date }
  }
  if ((Get-Date) -gt $end) { foreach ($r in $running) { "TIMEOUT $App $($r.j)"; Stop-Process -Id $r.p.Id -Force }; foreach ($j in $queue) { "NOT RUN $App $j" }; break }
  Start-Sleep -Milliseconds 400
}
foreach ($l in $logs) {
  if (-not (Test-Path $l) -or -not (Get-Item $l).Length) { "## $(Split-Path -Leaf $l): empty log"; continue }
  $t = @(Get-Content $l | Where-Object { $_ -match $bad }); if ($t) { "## $(Split-Path -Leaf $l)"; $t | ForEach-Object { $_.Substring(0, [Math]::Min(220, $_.Length)) } }
}
