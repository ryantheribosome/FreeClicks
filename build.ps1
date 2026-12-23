$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$compiler = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -ItemType Directory -Force bin | Out-Null
& $compiler /nologo /optimize+ /define:CLI /out:bin\fc-agent.exe src\Bridge.cs
if ($LASTEXITCODE) { throw 'CLI build failed' }
& $compiler /nologo /optimize+ /target:winexe /out:bin\FreeClicks.exe src\*.cs
if ($LASTEXITCODE) { throw 'App build failed' }
