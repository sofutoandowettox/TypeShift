$ErrorActionPreference='Stop'
dotnet publish -c Release -o out
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
$test=Start-Process -FilePath .\out\TypeShift.exe -ArgumentList '--test' -PassThru -Wait -WindowStyle Hidden
Get-Content test.log
if ($test.ExitCode -ne 0) { throw 'Tests failed' }
.\regression.ps1 -SkipBuild -Assembly out/TypeShift.dll
