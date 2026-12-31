param([string] $Out, [string[]] $Patterns = @('menu-*', 'ctx-*', 'drop-*'))
# Differences in the items of menus (one item per line, in no format textdiff.ps1 reads). U is upstream, F the fork.
function Items($f) { @(Get-Content $f | Where-Object { $_ -notmatch '^(MENU|TITLE)\b' -and $_.Trim() } | ForEach-Object { ($_ -replace '\s+', ' ').Trim() }) }
$compared = 0
foreach ($p in $Patterns) { foreach ($f in Get-ChildItem "$Out\winforms\$p.txt" | Where-Object BaseName -notmatch "state|ctx-diff-(wd|index)$|drop-wide" | Sort-Object Name) {
  $g = "$Out\avalonia\$($f.Name)"; if (-not (Test-Path $g)) { "== $($f.BaseName): NO FORK FILE"; continue }
  $u = Items $f.FullName; $k = Items $g; $compared++
  $a = @($u | Where-Object { $_ -notin $k }); $b = @($k | Where-Object { $_ -notin $u })
  "== $($f.BaseName): U $($u.Count) items, F $($k.Count) items" + $(if (-not $a -and -not $b) { ', same' })
  if ($a) { "   only U: $($a -join ' | ')" }; if ($b) { "   only F: $($b -join ' | ')" } } }
"compared $compared menus"
