# [기능]: Semari UI 레거시 정리 후 정밀 검수 1회 전체 실행 및 엄격한 Identity-Gate / 조건부 try-finally 복원 래퍼
# [작성자]: 윤승종

param(
    [string]$ProjectRoot = "E:\Unity_workSpace\Projects\GW_Devpirot"
)

$ErrorActionPreference = "Stop"

$canonicalProjectRoot = [System.IO.Path]::GetFullPath($ProjectRoot).TrimEnd('\', '/')
$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$receiptDir = Join-Path $canonicalProjectRoot "Temp\semari-ui-validation-20261108\audit-$timestamp"
if (-not (Test-Path $receiptDir)) {
    New-Item -ItemType Directory -Path $receiptDir -Force | Out-Null
}

Write-Host "=== Semari UI Post-Cleanup Validation Wrapper: $timestamp ==="
Write-Host "Canonical Project Root: $canonicalProjectRoot"
Write-Host "Receipt Directory: $receiptDir"

$scriptPath = Join-Path $canonicalProjectRoot "AgentScripts\VerifySemariUiAfterCleanup20261108.cs"
if (-not (Test-Path $scriptPath)) {
    throw "Runner script not found at path: $scriptPath"
}
$hash = (Get-FileHash -Path $scriptPath -Algorithm SHA256).Hash
Set-Content -Path (Join-Path $receiptDir "script-sha256.txt") -Value $hash -Encoding utf8
Write-Host "Runner Script SHA256: $hash"

function Invoke-UnityCmd {
    param(
        [string]$StepName,
        [string]$CommandArgs,
        [bool]$ExpectJson = $true
    )

    Write-Host "[Step: $StepName] Running: unity $CommandArgs"
    $cmdFile = Join-Path $receiptDir "$StepName-cmd.txt"
    $stdoutFile = Join-Path $receiptDir "$StepName-stdout.txt"
    $stderrFile = Join-Path $receiptDir "$StepName-stderr.txt"
    $exitFile = Join-Path $receiptDir "$StepName-exit.txt"

    Set-Content -Path $cmdFile -Value "unity $CommandArgs" -Encoding utf8

    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = "unity"
    $psi.Arguments = $CommandArgs
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true

    $proc = [System.Diagnostics.Process]::Start($psi)
    $stdout = $proc.StandardOutput.ReadToEnd()
    $stderr = $proc.StandardError.ReadToEnd()
    $proc.WaitForExit()
    $exitCode = $proc.ExitCode

    Set-Content -Path $stdoutFile -Value $stdout -Encoding utf8
    Set-Content -Path $stderrFile -Value $stderr -Encoding utf8
    Set-Content -Path $exitFile -Value $exitCode.ToString() -Encoding utf8

    if ($exitCode -ne 0) {
        throw "Unity command failed in step '$StepName' with native exit code $exitCode. Stderr: $stderr"
    }

    $parsedJson = $null
    if ($ExpectJson) {
        if ([string]::IsNullOrWhiteSpace($stdout)) {
            throw "Step '$StepName' expected JSON output but stdout was empty. Native exit code: $exitCode. Stderr: $stderr"
        }

        $rawJsonPath = Join-Path $receiptDir "$StepName-raw.json"
        Set-Content -Path $rawJsonPath -Value $stdout -Encoding utf8

        try {
            $parsedJson = $stdout | ConvertFrom-Json
        } catch {
            throw "Step '$StepName' failed to parse JSON output: $($_.Exception.Message). Raw stdout: $stdout"
        }

        $parsedPath = Join-Path $receiptDir "$StepName-parsed.json"
        Set-Content -Path $parsedPath -Value ($parsedJson | ConvertTo-Json -Depth 10) -Encoding utf8

        if ($parsedJson.PSObject.Properties['success'] -and -not $parsedJson.success) {
            $errDetail = if ($parsedJson.PSObject.Properties['errorMessage']) { $parsedJson.errorMessage } else { "unknown error" }
            throw "Unity JSON result indicates failure in step '$StepName': $errDetail"
        }
    }

    return @{
        ExitCode = $exitCode
        Stdout = $stdout
        Stderr = $stderr
        Json = $parsedJson
    }
}

$mutationBegun = $false
$originalScenePath = "Assets/_Game/Scenes/Bootstrap.unity"
$cleanupErrors = @()

try {
    # 1. ProjectVersion 검증
    $projectVersionPath = Join-Path $canonicalProjectRoot "ProjectSettings\ProjectVersion.txt"
    if (-not (Test-Path $projectVersionPath)) {
        throw "Identity-gate failed: ProjectVersion.txt does not exist at '$projectVersionPath'."
    }
    $pvContent = Get-Content $projectVersionPath -Raw
    $expectedVersion = ""
    if ($pvContent -match 'm_EditorVersion:\s*([^\r\n]+)') {
        $expectedVersion = $matches[1].Trim()
    }
    Write-Host "[Gate 1/4] Expected ProjectVersion confirmed: $expectedVersion"

    # 2. Global Status Identity-Gate
    Write-Host "[Gate 2/4] Checking global Unity status..."
    $statusRes = Invoke-UnityCmd -StepName "status-pre" -CommandArgs "status --json" -ExpectJson $true
    $statusObj = $statusRes.Json
    if (-not $statusObj -or -not $statusObj.success) {
        throw "Identity-gate failed: 'unity status' query returned success=false."
    }

    $matchedInstances = @()
    if ($statusObj.data -and $statusObj.data.instances) {
        foreach ($inst in $statusObj.data.instances) {
            if ($inst.projectPath) {
                $instProj = [System.IO.Path]::GetFullPath($inst.projectPath).TrimEnd('\', '/')
                if ($instProj -ieq $canonicalProjectRoot) {
                    $matchedInstances += $inst
                }
            }
        }
    }

    if ($matchedInstances.Count -eq 0) {
        throw "Identity-gate failed: No active Unity editor matches canonical project '$canonicalProjectRoot'."
    }
    $targetInst = $matchedInstances[0]
    Write-Host "Target Instance Confirmed: PID=$($targetInst.pid), Port=$($targetInst.port), Version=$($targetInst.version)"

    # 3. Targeted Preflight Gate
    Write-Host "[Gate 3/4] Verifying targeted editor status..."
    $editorStatusRes = Invoke-UnityCmd -StepName "editor-status-preflight" -CommandArgs "command editor status --project-path `"$canonicalProjectRoot`" --json" -ExpectJson $true
    $es = $editorStatusRes.Json
    if ($es.status -ne "ready" -or $es.compiling -ne $false -or $es.playMode -ne "stopped") {
        throw "Preflight gate failed: editor status is not ready or currently compiling/playing."
    }

    # 4. Scene Gate
    Write-Host "[Gate 4/4] Ensuring TitleScene is active and clean..."
    $sceneRes = Invoke-UnityCmd -StepName "scene-list-preflight" -CommandArgs "command scene list_open --project-path `"$canonicalProjectRoot`" --json" -ExpectJson $true
    $scObj = $sceneRes.Json
    $needsTitleOpen = $true
    if ($scObj -and $scObj.scenes -and $scObj.scenes.Count -eq 1) {
        if ($scObj.scenes[0].path -eq $originalScenePath) {
            $needsTitleOpen = $false
        }
    }
    if ($needsTitleOpen) {
        $null = Invoke-UnityCmd -StepName "open-title-scene" -CommandArgs "command scene open --project-path `"$canonicalProjectRoot`" --path `"$originalScenePath`" --json" -ExpectJson $true
    }

    # 5. PlayMode 시작 및 런타임 실측 실행
    $mutationBegun = $true
    Write-Host "All gates passed successfully. Starting PlayMode..."

    # Auto-tick 설정
    $null = Invoke-UnityCmd -StepName "set-autotick" -CommandArgs "command editor set_auto_tick --project-path `"$canonicalProjectRoot`" --enabled true --json" -ExpectJson $true

    # PlayMode 시작
    $null = Invoke-UnityCmd -StepName "play-start" -CommandArgs "command editor.playmode start --project-path `"$canonicalProjectRoot`" --json" -ExpectJson $true

    # Title -> Lobby 자동 전환 대기 (약 3초)
    Start-Sleep -Seconds 3

    # C# 런타임 정밀 검증 스크립트 실행 (Timeout: 150초)
    Write-Host "[Audit] Running VerifySemariUiAfterCleanup20261108.RunRuntimeAudit (Timeout: 150s)..."
    $runRes = Invoke-UnityCmd -StepName "script-run" -CommandArgs "command script run --project-path `"$canonicalProjectRoot`" --file `"AgentScripts/VerifySemariUiAfterCleanup20261108.cs`" --entry `"Semari.Verification.VerifySemariUiAfterCleanup20261108.RunRuntimeAudit`" --timeout 150 --json" -ExpectJson $true
    Write-Host "[Audit] Script execution completed."

} finally {
    Write-Host "=== Finally Cleanup Block ==="
    if ($mutationBegun) {
        try {
            Write-Host "[Cleanup] Stopping PlayMode..."
            $null = Invoke-UnityCmd -StepName "play-stop" -CommandArgs "command editor.playmode stop --project-path `"$canonicalProjectRoot`" --json" -ExpectJson $true
        } catch {
            $cleanupErrors += "PlayMode stop failure: $_"
            Write-Warning "PlayMode stop failed: $_"
        }

        try {
            Write-Host "[Cleanup] Restoring TitleScene..."
            $null = Invoke-UnityCmd -StepName "scene-restore" -CommandArgs "command scene open --project-path `"$canonicalProjectRoot`" --path `"$originalScenePath`" --json" -ExpectJson $true
        } catch {
            $cleanupErrors += "Scene restore failure: $_"
            Write-Warning "Scene restore failed: $_"
        }

        try {
            Write-Host "[Cleanup] Verifying final editor status..."
            $null = Invoke-UnityCmd -StepName "status-post" -CommandArgs "command editor status --project-path `"$canonicalProjectRoot`" --json" -ExpectJson $true
        } catch {
            $cleanupErrors += "Final status check failure: $_"
            Write-Warning "Final status check failed: $_"
        }

        if ($cleanupErrors.Count -gt 0) {
            throw "Wrapper cleanup failed with $($cleanupErrors.Count) errors: $($cleanupErrors -join ' | ')"
        }
    }
}

Write-Host "=== Semari UI Post-Cleanup Validation Finished: Receipts in $receiptDir ==="
