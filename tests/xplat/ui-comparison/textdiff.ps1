param([string] $Out, [string[]] $Patterns = @('*'))
# Differences in the texts, titles, sizes and states that the windows report to UI Automation. U is upstream, F the fork.
$skip = '^(Avalonia\.|GitExtensions\.|GitUI|System\.|\.\.\.$|Row \d|.* Row \d+$)'
function Load($f) {
  $title = ''; $it = [ordered]@{}
  foreach ($l in [IO.File]::ReadAllLines($f)) {
    if ($l.StartsWith('TITLE:')) { $title = $l; continue }
    if ($l -notmatch "^(\w+) '(.*?)'(?: value='(.*?)')?((?: \[\w+\]| \{.*?\})*)$") { continue }
    $n = $Matches[2].Trim().TrimEnd(':').Trim(); $v = "$($Matches[3])".Trim(); $st = @([regex]::Matches("$($Matches[4])", '\[(\w+)\]') | % { $_.Groups[1].Value })
    foreach ($x in $n, $v) { if (-not $x -or $x -match $skip -or $x.Length -gt 160) { continue }
      $x = ($x -replace '\s+', ' ' -replace 'xplat-sbs-s\d', 'X' -replace '\\(wf|av)\\', '\S\' -replace '/(wf|av)/', '/S/'); $k = $x.ToLowerInvariant()
      if (-not $it.Contains($k)) { $it[$k] = @{ n = $x; s = [Collections.Generic.HashSet[string]]::new() } }; foreach ($q in $st) { [void]$it[$k].s.Add($q) } } }
  @{ t = $title; i = $it } }
foreach ($f in Get-ChildItem "$Out\winforms\*.txt" | Sort-Object Name) {
  $b = $f.BaseName; if ($b -like 'op-*' -or -not ($Patterns | ? { $b -like $_ })) { continue }
  $g = "$Out\avalonia\$($f.Name)"; if (-not (Test-Path $g)) { "== ${b}: NO FORK FILE"; continue }
  $u = Load $f.FullName; $k = Load $g; $o = @()
  $tu = $u.t -replace '^TITLE: | *SIZE.*$' -replace 'xplat-sbs-s\d', 'X' -replace '\\(wf|av)\\', '\S\'; $tk = $k.t -replace '^TITLE: | *SIZE.*$' -replace 'xplat-sbs-s\d', 'X' -replace '\\(wf|av)\\', '\S\'; if ($tu -ne $tk) { $o += "   title  U <$tu> F <$tk>" }
  $su = [regex]::Match($u.t, '(\d+)x(\d+)$'); $sk = [regex]::Match($k.t, '(\d+)x(\d+)$')
  if ($su.Success -and $sk.Success -and (1, 2 | ? { [Math]::Abs([int]$su.Groups[$_].Value - [int]$sk.Groups[$_].Value) -gt 8 })) { $o += "   size   U $su F $sk" }
  $a = @($u.i.Keys | ? { -not $k.i.Contains($_) } | % { $u.i[$_].n }); $c = @($k.i.Keys | ? { -not $u.i.Contains($_) } | % { $k.i[$_].n })
  if ($a) { $o += "   only U: $(($a | Select-Object -First 45) -join ' | ')" }; if ($c) { $o += "   only F: $(($c | Select-Object -First 45) -join ' | ')" }
  foreach ($q in $u.i.Keys) { if ($k.i.Contains($q)) { foreach ($s in 'disabled', 'On', 'Indeterminate', 'selected') { if ($u.i[$q].s.Contains($s) -ne $k.i[$q].s.Contains($s)) { $o += "   state  '$($u.i[$q].n)' $s in $(if ($u.i[$q].s.Contains($s)) { 'U' } else { 'F' }) only" } } } }
  if ($o) { "== $b"; $o } else { "== ${b}: same" } }
