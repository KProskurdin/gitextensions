param([string] $Out, [string[]] $Names, [string] $File, [double] $Scale = 0.7, [string] $Fork = '')
# One picture with the named captures under each other, upstream left and the fork right. -Fork takes the fork's pictures from
# another output folder, to compare retakes. Names may be wildcards; $File is the picture to write.
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'; $half = 950; $most = 6000
$left = "$Out\winforms"; $right = "$(if ($Fork) { $Fork } else { $Out })\avalonia"
$all = @(Get-ChildItem "$left\*.png", "$right\*.png" -ErrorAction SilentlyContinue | ForEach-Object BaseName | Sort-Object -Unique)
$list = @($Names -split ',' | ForEach-Object { $n = $_.Trim(); $m = @($all | Where-Object { $_ -like $n }); if ($m) { $m } else { Write-Warning "no picture $n" } })
$o = [Drawing.Bitmap]::new(2 * $half, $most); $g = [Drawing.Graphics]::FromImage($o); $g.Clear('Gray'); $g.InterpolationMode = 'HighQualityBicubic'
$font = [Drawing.Font]::new('Segoe UI', 11); $y = 0; $n = 0
foreach ($k in $list) {
  $pics = @($left, $right | ForEach-Object { $f = "$_\$k.png"; if (Test-Path $f) { [Drawing.Bitmap]::new($f) } else { $null } })
  $h = 0; foreach ($i in $pics) { if ($i) { $h = [Math]::Max($h, [int]($i.Height * [Math]::Min($Scale, ($half - 10) / $i.Width))) } }
  if ($y + $h + 24 -gt $most) { Write-Warning "no room for $k and the ones after it"; break }
  $g.DrawString($k, $font, [Drawing.Brushes]::White, [float]2, [float]$y); $y += 22
  for ($c = 0; $c -lt 2; $c++) { $i = $pics[$c]; if ($i) { $s = [Math]::Min($Scale, ($half - 10) / $i.Width); $g.DrawImage($i, [Drawing.Rectangle]::new($c * $half, $y, [int]($i.Width * $s), [int]($i.Height * $s))); $i.Dispose() } else { $g.DrawString('no picture', $font, [Drawing.Brushes]::Yellow, [float]($c * $half), [float]$y); $h = [Math]::Max($h, 24) } }
  $y += $h + 8; $n++
}
$g.Dispose(); if (-not $n) { throw 'nothing to show' }
$r = $o.Clone([Drawing.Rectangle]::new(0, 0, 2 * $half, $y), $o.PixelFormat); $r.Save($File); $r.Dispose(); $o.Dispose(); "$n pairs in $File"
