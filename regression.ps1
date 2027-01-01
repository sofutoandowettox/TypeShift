param([string]$Assembly = "bin/Release/net10.0-windows/TypeShift.dll", [switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (!$SkipBuild) {
        dotnet build LanguageFix.csproj -c Release
        if ($LASTEXITCODE) {throw 'Build failed'}
    }
    $report = 'bin/regression.json'
    dotnet run --project tests/Regression.csproj -c Release -- $Assembly $report
    if ($LASTEXITCODE) {throw 'Benchmark failed'}
    $current=Get-Content $report -Raw | ConvertFrom-Json
    $baseline=Get-Content 'tests/reports/2.4.0.json' -Raw | ConvertFrom-Json
    if ($current.corpus -ne $baseline.corpus) { throw 'Corpus changed. Re-run the reference version on the same corpus before comparing.' }
    $issues=foreach ($category in $baseline.stats) {
        $actual=$current.stats | Where-Object name -eq $category.name
        if (!$actual -or $actual.errors -gt $category.errors) {
            "$($category.name) - errors $($actual.errors), limit $($category.errors)"
        }
    }
    if ($issues) {throw ($issues -join [Environment]::NewLine)}
    Write-Output "PASS $($current.total) cases, version $($current.version)"
    $contextReport = 'bin/context-regression.json'
    dotnet run --no-build --project tests/Regression.csproj -c Release -- $Assembly $contextReport --context
    if ($LASTEXITCODE) {throw 'Context benchmark failed'}
    $ctx = Get-Content $contextReport -Raw | ConvertFrom-Json
    $reference = Get-Content 'tests/reports/context-2.4.0.json' -Raw | ConvertFrom-Json
    if ($ctx.corpus -ne $reference.corpus -or $ctx.total -ne $reference.total -or
        ($ctx.stats | Measure-Object errors -Sum).Sum -ne 0) {throw 'Context regression or changed corpus'}
    Write-Output "PASS $($ctx.total) context cases"
    $switchReport = 'bin/switches.json'
    dotnet run --no-build --project tests/Regression.csproj -c Release -- $Assembly $switchReport --switches
    if ($LASTEXITCODE) {throw 'Switch benchmark failed'}
    $switches = Get-Content $switchReport -Raw | ConvertFrom-Json
    $reference = Get-Content 'tests/reports/switches-2.5.0.json' -Raw | ConvertFrom-Json
    if ($switches.corpus -ne $reference.corpus -or $switches.total -ne $reference.total -or
        ($switches.stats | Measure-Object errors -Sum).Sum -ne 0) {throw 'Switch regression or changed corpus'}
    Write-Output "PASS $($switches.total) switch and punctuation cases"
    $typoReport = 'bin/typos.json'
    dotnet run --no-build --project tests/Regression.csproj -c Release -- $Assembly $typoReport --typos
    if ($LASTEXITCODE) {throw 'Typo benchmark failed'}
    $typos = Get-Content $typoReport -Raw | ConvertFrom-Json
    $reference = Get-Content 'tests/reports/typos-2.7.0.json' -Raw | ConvertFrom-Json
    if ($typos.corpus -ne $reference.corpus -or $typos.total -ne $reference.total) {throw 'Typo corpus changed'}
    foreach ($category in $reference.stats) {
        $actual = $typos.stats | Where-Object name -eq $category.name
        if (!$actual -or $actual.errors -gt $category.errors) {throw "Typo regression in $($category.name)"}
    }
    Write-Output "PASS $($typos.total) typo and preservation cases within limits"
    $lengthReport = 'bin/lengths.json'
    dotnet run --no-build --project tests/Regression.csproj -c Release -- $Assembly $lengthReport --lengths
    if ($LASTEXITCODE) {throw 'Length benchmark failed'}
    $lengths = Get-Content $lengthReport -Raw | ConvertFrom-Json
    $reference = Get-Content 'tests/reports/lengths-2.7.0.json' -Raw | ConvertFrom-Json
    if ($lengths.corpus -ne $reference.corpus -or $lengths.total -ne $reference.total) {throw 'Length corpus changed'}
    foreach ($category in $reference.stats) {
        $actual = $lengths.stats | Where-Object name -eq $category.name
        if (!$actual -or $actual.errors -gt $category.errors) {throw "Length regression in $($category.name)"}
    }
    Write-Output "PASS $($lengths.total) length and preservation cases within limits"
    dotnet run --no-build --project tests/Regression.csproj -c Release -- $Assembly bin/starts.json --starts
    if ($LASTEXITCODE) {throw 'Sentence benchmark failed'}
    $starts=Get-Content bin/starts.json -Raw | ConvertFrom-Json
    $reference=Get-Content tests/reports/starts-2.9.0.json -Raw | ConvertFrom-Json
    if ($starts.corpus -ne $reference.corpus -or ($starts.stats | Measure-Object errors -Sum).Sum -ne 0) {throw 'Sentence regression'}
    Write-Output "PASS $($starts.total) sentence cases"
    dotnet run --no-build --project tests/Regression.csproj -c Release -- $Assembly bin/everyday.json --everyday
    if ($LASTEXITCODE) {throw 'Everyday benchmark failed'}
    $everyday=Get-Content bin/everyday.json -Raw | ConvertFrom-Json
    $reference=Get-Content tests/reports/everyday-2.9.1.json -Raw | ConvertFrom-Json
    if ($everyday.corpus -ne $reference.corpus -or $everyday.total -ne $reference.total -or ($everyday.stats | Measure-Object errors -Sum).Sum -ne 0) {throw 'Everyday regression'}
    Write-Output "PASS $($everyday.total) everyday cases"
}
finally { Pop-Location }
