[CmdletBinding()]
param(
    [string]$UnityPath = ""
)

$ErrorActionPreference = "Stop"

function Resolve-Unity2022Exe {
    param([string]$OverridePath)

    $targetVersion = "2022.3.62f3"
    $candidates = New-Object System.Collections.Generic.List[string]

    if (-not [string]::IsNullOrWhiteSpace($OverridePath)) {
        $candidates.Add($OverridePath)
    }
    else {
        $hubV2 = Join-Path $env:APPDATA "UnityHub\editors-v2.json"
        if (Test-Path $hubV2) {
            try {
                $raw = Get-Content -Path $hubV2 -Raw -Encoding UTF8
                $pattern = '"version"\s*:\s*"' + [regex]::Escape($targetVersion) + '".*?"location"\s*:\s*\["([^"]+)"'
                $match = [regex]::Match($raw, $pattern, [System.Text.RegularExpressions.RegexOptions]::Singleline)
                if ($match.Success) {
                    $unescaped = $match.Groups[1].Value -replace '\\\\', '\'
                    $candidates.Add($unescaped)
                }
            }
            catch {
                Write-Warning "Failed to read $hubV2 : $_"
            }
        }

        $hubV1 = Join-Path $env:APPDATA "UnityHub\editors.json"
        if (Test-Path $hubV1) {
            try {
                $json = Get-Content -Path $hubV1 -Raw -Encoding UTF8 | ConvertFrom-Json
                $prop = $json.PSObject.Properties[$targetVersion]
                if ($prop -and $prop.Value.location) {
                    foreach ($loc in $prop.Value.location) {
                        $candidates.Add([string]$loc)
                    }
                }
            }
            catch {
                Write-Warning "Failed to parse $hubV1 : $_"
            }
        }

        foreach ($drive in @("C:", "D:", "E:")) {
            $candidates.Add("$drive\Program Files\Unity\Hub\Editor\$targetVersion\Editor\Unity.exe")
            $candidates.Add("$drive\Unity\Hub\Editor\$targetVersion\Editor\Unity.exe")
            $candidates.Add("$drive\Program Files\Unity\$targetVersion\Editor\Unity.exe")
        }

        foreach ($regRoot in @(
            "HKCU:\Software\Unity Technologies\Installer\Unity*",
            "HKLM:\SOFTWARE\Unity Technologies\Installer\Unity*"
        )) {
            Get-ItemProperty -Path $regRoot -ErrorAction SilentlyContinue | ForEach-Object {
                foreach ($propName in @("Location x64", "Location")) {
                    $val = $_.PSObject.Properties[$propName]
                    if ($val -and $val.Value) {
                        $candidates.Add((Join-Path ([string]$val.Value) "Editor\Unity.exe"))
                    }
                }
            }
        }
    }

    $seen = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($raw in $candidates) {
        if ([string]::IsNullOrWhiteSpace($raw)) { continue }
        $path = $raw.Trim('"')
        if (-not $seen.Add($path)) { continue }
        if (-not (Test-Path $path)) { continue }
        $ver = (Get-Item $path).VersionInfo.ProductVersion
        if ($ver -like "$targetVersion*") {
            return $path
        }
    }

    throw "Unity $targetVersion executable not found. Pass -UnityPath explicitly."
}

function Invoke-UnityBatch {
    param(
        [string]$ExePath,
        [string[]]$Arguments
    )

    $proc = Start-Process -FilePath $ExePath -ArgumentList $Arguments -Wait -PassThru
    return [int]$proc.ExitCode
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot "unity"
$logDir = Join-Path $projectPath "Logs"
$validatorLog = Join-Path $logDir "build_validator.log"
$testLog = Join-Path $logDir "editmode_tests.log"
$resultsXml = Join-Path $logDir "editmode_results.xml"

if (-not (Test-Path $projectPath)) {
    Write-Error "Unity project path not found: $projectPath"
    exit 1
}

New-Item -ItemType Directory -Force -Path $logDir | Out-Null

$unityExe = Resolve-Unity2022Exe -OverridePath $UnityPath
$productVer = (Get-Item $unityExe).VersionInfo.ProductVersion
Write-Output "Using Unity: $unityExe ($productVer)"

# Stage 1: BuildValidator.RunBatchCheck
Write-Output ""
Write-Output "=== Stage 1: BuildValidator.RunBatchCheck ==="
if (Test-Path $validatorLog) { Remove-Item $validatorLog -Force }

$validatorArgs = @(
    "-batchmode",
    "-nographics",
    "-projectPath", "`"$projectPath`"",
    "-executeMethod", "InkBlade.Editor.BuildValidator.RunBatchCheck",
    "-quit",
    "-logFile", "`"$validatorLog`""
)
$validatorExit = Invoke-UnityBatch -ExePath $unityExe -Arguments $validatorArgs
Write-Output "BuildValidator ExitCode: $validatorExit"

if (Test-Path $validatorLog) {
    $lines = Select-String -Path $validatorLog -Pattern "\[BuildValidator\]" | ForEach-Object { $_.Line }
    if ($lines) {
        $lines | ForEach-Object { Write-Output $_ }
    }
    if ($validatorExit -ne 0) {
        Write-Output "--- BuildValidator Error Excerpt ---"
        Select-String -Path $validatorLog -Pattern "error CS|Exception:|Compilation failed|Scripts have compiler errors" |
            Select-Object -First 40 | ForEach-Object { Write-Output $_.Line }
    }
}
else {
    Write-Output "WARNING: Validator log missing: $validatorLog"
}

# Stage 2: EditMode NUnit Tests
# Note: -runTests exits automatically in Unity Test Framework 1.1.33 when tests finish.
Write-Output ""
Write-Output "=== Stage 2: EditMode NUnit Tests ==="
if (Test-Path $testLog) { Remove-Item $testLog -Force }
if (Test-Path $resultsXml) { Remove-Item $resultsXml -Force }

$testArgs = @(
    "-batchmode",
    "-nographics",
    "-projectPath", "`"$projectPath`"",
    "-runTests",
    "-testPlatform", "EditMode",
    "-testResults", "`"$resultsXml`"",
    "-logFile", "`"$testLog`""
)
$testExit = Invoke-UnityBatch -ExePath $unityExe -Arguments $testArgs
Write-Output "EditMode Tests ExitCode: $testExit"

$total = 0
$passed = 0
$failed = -1
$inconclusive = 0
$skipped = 0

if (Test-Path $resultsXml) {
    [xml]$xml = Get-Content -Path $resultsXml -Raw
    $runNode = $xml.'test-run'
    $total = [int]$runNode.total
    $passed = [int]$runNode.passed
    $failed = [int]$runNode.failed
    $inconclusive = [int]$runNode.inconclusive
    $skipped = [int]$runNode.skipped
    Write-Output "EditMode Summary: Total=$total Passed=$passed Failed=$failed Inconclusive=$inconclusive Skipped=$skipped"
    $cases = $xml.SelectNodes("//test-case")
    foreach ($tc in $cases) {
        Write-Output "  [$($tc.result)] $($tc.fullname) ($($tc.duration)s)"
    }
}
else {
    Write-Output "ERROR: Test results XML not generated: $resultsXml"
    if (Test-Path $testLog) {
        Select-String -Path $testLog -Pattern "error CS|Exception:|Compilation failed" |
            Select-Object -First 40 | ForEach-Object { Write-Output $_.Line }
    }
}

$allOk = ($validatorExit -eq 0) -and ($testExit -eq 0) -and (Test-Path $resultsXml) -and ($total -ge 32) -and ($passed -eq $total) -and ($failed -eq 0)
Write-Output ""
if ($allOk) {
    Write-Output "CHECK_UNITY: PASS"
    exit 0
}
else {
    Write-Output "CHECK_UNITY: FAIL (validatorExit=$validatorExit testExit=$testExit passed=$passed failed=$failed)"
    exit 1
}
