param(
    [Parameter(Mandatory = $true)][string]$Title,
    [string]$OutputPath = $env:GITHUB_STEP_SUMMARY
)

$ErrorActionPreference = 'Stop'
if (-not $OutputPath) { throw 'A summary output path is required.' }
if (-not $env:QUALITY_STEPS_JSON) { throw 'QUALITY_STEPS_JSON is required.' }
$steps = $env:QUALITY_STEPS_JSON | ConvertFrom-Json -AsHashtable
$labels = [ordered]@{
    dependencies = 'Dependency installation'
    audit = 'Dependency security audit'
    lint = 'Lint'
    formatting = 'Configuration formatting'
    unit = 'Unit tests'
    build = 'Production build'
    integration = 'SQL integration tests'
    presentation = 'Presentation journeys'
    e2e = 'Real API journeys'
}
$lines = @("## $Title", '', '| Check | Result |', '| --- | --- |')
foreach ($entry in $labels.GetEnumerator()) {
    if ($steps.ContainsKey($entry.Key)) {
        $lines += "| $($entry.Value) | $($steps[$entry.Key].outcome) |"
    }
}
$lines += @('', 'Test counts and timings are in the step logs. TRX, JUnit, browser reports and failure evidence are attached as artifacts when produced.',
    'Missing reports or skipped steps do not imply that checks passed.')
$lines | Add-Content -LiteralPath $OutputPath -Encoding utf8
