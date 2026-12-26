# Lance les tests Windows choisis, puis vérifie que chacun a donné un résultat.
param([Parameter(Mandatory)][string]$Filter, [string]$LongestTest = '20m')

$project = 'tests/ShintView.Windows.Tests'
$expected = @(dotnet test $project --no-build --list-tests --filter $Filter | Select-String '^    ShintView\.').Count

dotnet test $project --no-build --filter $Filter --logger 'console;verbosity=detailed' --logger 'trx;LogFileName=results.trx' `
    --results-directory TestResults --blame-hang-timeout $LongestTest
$code = $LASTEXITCODE

$counted = [int]([xml](Get-Content TestResults/results.trx)).TestRun.ResultSummary.Counters.total
if ($expected -eq 0 -or $counted -ne $expected) {
    Write-Output "::error::$expected tests choisis, $counted résultats."
    exit 1
}

exit $code
