param([int] $Slots = 7, [switch] $SkipBuild)
# Builds upstream (Release) and the fork, and gives every slot (%TEMP%\xk-sbs-s<n>) its own copy of both. A slot is one
# isolated instance: apps, settings, git configuration and test repositories; one job runs in one slot at a time.
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$forkBuild = "$repo\artifacts\ui-comparison-build\" # not the normal output, which a running fork would lock
if (-not $SkipBuild) {
  dotnet build "$repo\src\app\GitExtensions\GitExtensions.csproj" -c Release -v q --nologo; if ($LASTEXITCODE) { throw 'the upstream build failed' }
  dotnet build "$repo\src\xk\GitExtensions.XK.App\GitExtensions.XK.App.csproj" -v q --nologo "-p:ArtifactsDir=$forkBuild"; if ($LASTEXITCODE) { throw 'the build of the fork failed' }
}
$from = @{ winforms = "$repo\artifacts\Release\bin\GitExtensions\net10.0-windows"; avalonia = "${forkBuild}bin\xk\GitExtensions.XK.App\net10.0" }
$exe = @{ winforms = 'GitExtensions'; avalonia = 'GitExtensionsXK' }
foreach ($a in $from.Keys) { if (-not (Test-Path "$($from[$a])\$($exe[$a]).exe")) { throw "no build in $($from[$a])" } }
foreach ($n in 1..$Slots) {
  $work = "$env:TEMP\xk-sbs-s$n"
  if (Get-Process $exe.Values -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$work\*" }) { throw "slot $n is in use" }
  foreach ($a in $from.Keys) {
    robocopy $from[$a] "$work\$a-app" /E /XD linux-* osx* maccatalyst* browser* android* ios* tvos* /XF *.pdb /R:3 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -lt 0 -or $LASTEXITCODE -ge 8) { throw "copying $a to slot $n failed; a process of an earlier run may still use a file there" }
  }
  # Portable: upstream keeps its settings beside its program instead of in the user's profile.
  $c = "$work\winforms-app\GitExtensions.dll.config"; $t = (Get-Content $c -Raw) -replace '(<setting name="IsPortable" serializeAs="String">\s*<value>)False', '${1}True'
  if ($t -notmatch 'name="IsPortable" serializeAs="String">\s*<value>True') { throw "no IsPortable setting in $c; upstream would use the user's own settings" }
  Set-Content $c $t -NoNewline
  Copy-Item "$PSScriptRoot\gitconfig" "$work\gitconfig" -Force
}
"$Slots slots are ready; upstream code of $(git -C $repo log -1 --format='%h %cs' -- src/app src/plugins), fork at $(git -C $repo log -1 --format=%h)$(if (git -C $repo status --porcelain) { ' with uncommitted changes' })"
exit 0
