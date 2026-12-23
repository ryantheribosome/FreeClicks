$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
& .\build.ps1
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /main:FreeClicks.Fixture /out:bin\Smoke.exe src\*.cs tests\Smoke.cs
if ($LASTEXITCODE) { throw 'Fixture build failed' }
& .\bin\Smoke.exe
if ($LASTEXITCODE) { throw 'Smoke test failed' }
