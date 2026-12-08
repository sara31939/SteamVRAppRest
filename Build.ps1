$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$output = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $output -Force | Out-Null
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$output\SteamVRAppRest.exe" "$PSScriptRoot\App.cs" "$PSScriptRoot\AssemblyInfo.cs"
if ($LASTEXITCODE -ne 0) { throw 'C# build failed.' }
Copy-Item -LiteralPath "$PSScriptRoot\Install.cmd", "$PSScriptRoot\README.txt" -Destination $output -Force
Compress-Archive -LiteralPath "$output\SteamVRAppRest.exe", "$output\Install.cmd", "$output\README.txt", "$PSScriptRoot\App.cs", "$PSScriptRoot\AssemblyInfo.cs", "$PSScriptRoot\Build.ps1" -DestinationPath "$PSScriptRoot\SteamVRAppRest-Windows11-x64.zip" -Force
Get-FileHash -LiteralPath "$PSScriptRoot\SteamVRAppRest-Windows11-x64.zip" -Algorithm SHA256
