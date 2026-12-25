[CmdletBinding()]
param(
    [switch]$Test,
    [string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$version = '1.2'
$project = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$build = Join-Path $project "Build\v$version"
if ([IO.Path]::GetFileName($project) -eq 'outputs' -and (Test-Path -LiteralPath (Join-Path $project '..\work') -PathType Container)) {
    $build = [IO.Path]::GetFullPath((Join-Path $project "..\work\Build\v$version"))
}
if (-not $OutputDirectory) {
    $OutputDirectory = if ($Test) { $build } else { Join-Path $project 'Release' }
}
$OutputDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
[IO.Directory]::CreateDirectory($build) | Out-Null
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null

$dotnet = (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source
$sdkRoot = Join-Path (Split-Path -Parent $dotnet) 'sdk'
$compiler = Join-Path $sdkRoot '8.0.202\Roslyn\bincore\csc.dll'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Get-ChildItem -LiteralPath $sdkRoot -Directory |
        Where-Object { $_.Name -match '^\d+\.\d+\.\d+$' } |
        Sort-Object { [version]$_.Name } -Descending |
        ForEach-Object { Join-Path $_.FullName 'Roslyn\bincore\csc.dll' } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
        Select-Object -First 1
    if (-not $compiler) { throw 'Install the .NET SDK (8.0.202 recommended).' }
}
$refDir = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
if (-not (Test-Path -LiteralPath $refDir)) { throw 'Install the .NET Framework 4.8 Targeting Pack.' }
$references = foreach ($lib in 'mscorlib','System','System.Core','System.Xaml','System.Xml','WindowsBase','PresentationCore','PresentationFramework') {
    "/r:$refDir\$lib.dll"
}
$files = foreach ($stem in 'Hardware','App','Chrome','Range') { Join-Path $PSScriptRoot "$stem-v$version.cs" }
if ($Test) {
    $dest = Join-Path $OutputDirectory "PowerSwitch-Tests-v$version.exe"
    $argsForBuild = @((Join-Path $PSScriptRoot "Tests-v$version.cs"), '/main:PowerSwitch.Tests', '/target:exe', "/out:$dest")
} else {
    # Keep the original assembly name so existing executables can be reproduced byte for byte.
    $compiled = Join-Path $build 'PowerSwitch-1.2.exe'
    $dest = Join-Path $OutputDirectory "PowerSwitch-v$version.exe"
    $argsForBuild = @('/target:winexe', "/out:$compiled")
}
& $dotnet $compiler /noconfig /nostdlib /platform:x64 /nologo /deterministic+ /optimize+ /utf8output "/win32icon:$PSScriptRoot\PowerSwitch-v$version.ico" "/win32manifest:$PSScriptRoot\PowerSwitch-v$version.manifest" @references @files @argsForBuild
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)." }
if (-not $Test) { Copy-Item -LiteralPath $compiled -Destination $dest -Force }
Write-Output $dest
