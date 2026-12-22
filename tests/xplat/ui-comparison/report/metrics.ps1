param([string] $Root)
# Writes the sizes of all pairs and the share of their area that differs to metrics.json.
$files = foreach ($d in '', 'dark\') { Get-ChildItem "$Root\$($d)winforms\*.png" -EA 0 | ? { Test-Path "$Root\$($d)avalonia\$($_.Name)" } | % { [pscustomobject]@{ k = "$($d -replace '\\','/')$($_.BaseName)"; a = $_.FullName; b = "$Root\$($d)avalonia\$($_.Name)" } } }
$src = Get-Content "$PSScriptRoot\Cmp.cs" -Raw; $dll = "$env:TEMP\xplat-sbs-cmp-$([Math]::Abs($src.GetHashCode())).dll"
Add-Type -TypeDefinition $src -OutputAssembly $dll -ReferencedAssemblies System.Drawing.Common, System.Drawing.Primitives, System.Runtime, System.Runtime.InteropServices, System.Private.Windows.GdiPlus, System.Private.Windows.Core -EA SilentlyContinue
$r = $files | % -ThrottleLimit 6 -Parallel { if (-not ('PairCmp' -as [type])) { Add-Type -AssemblyName System.Drawing.Common; Add-Type -Path $using:dll }; try { $v = [PairCmp]::Do($_.a, $_.b, 6, 24) -split '\|'; [pscustomobject]@{ k = $_.k; uw = [int]$v[0]; uh = [int]$v[1]; fw = [int]$v[2]; fh = [int]$v[3]; d = [double]$v[4] } } catch { "$($_)" | Out-Host } }
$r | Sort-Object k | ConvertTo-Json -Compress | Set-Content "$Root\metrics.json"; "$(@($r).Count) pairs of $(@($files).Count)"
