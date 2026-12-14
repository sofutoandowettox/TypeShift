.\check.ps1
$test=Start-Process -FilePath .\out\TypeShift.exe -ArgumentList '--probe' -Wait -WindowStyle Hidden -PassThru
Get-Content probe.log
if ($test.ExitCode -ne 0) { throw 'Probe failed' }
