$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (Get-Process vrserver -ErrorAction SilentlyContinue) { throw 'Stop SteamVR before running the isolated regression tests.' }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$testRoot = Join-Path $PSScriptRoot ('.validation\run-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testRoot -Force | Out-Null
& $compiler /nologo /target:winexe /platform:x64 /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$testRoot\Allowed.exe" "$PSScriptRoot\tests\WindowProbe.cs"
if ($LASTEXITCODE -ne 0) { throw 'Probe build failed.' }
Copy-Item -LiteralPath "$testRoot\Allowed.exe" -Destination "$testRoot\Baballonia.exe"
& $compiler /nologo /target:exe /platform:x64 /r:System.Windows.Forms.dll /r:System.Drawing.dll /main:Regression "/out:$testRoot\Regression.exe" "$PSScriptRoot\App.cs" "$PSScriptRoot\AssemblyInfo.cs" "$PSScriptRoot\tests\Regression.cs"
if ($LASTEXITCODE -ne 0) { throw 'Regression build failed.' }
& "$testRoot\Regression.exe" $testRoot
if ($LASTEXITCODE -ne 0) { throw 'Regression tests failed.' }
