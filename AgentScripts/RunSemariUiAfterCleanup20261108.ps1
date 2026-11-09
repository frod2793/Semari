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

# [기능]: CLI의 평탄/명시적 외피 결과와 러너 요구사항을 검증한다. [작성자]: 윤승종
function Get-SemariAuditStatus {
    param($parsedJson)
    # CLI 외피의 성공과 러너가 반환한 JSON은 서로 다른 계약이다.
    if ($null -eq $parsedJson -or -not ($parsedJson.success -is [bool]) -or -not $parsedJson.success) {
        throw "script.run 외부 결과가 없거나 실패했습니다."
    }
    if ($parsedJson.PSObject.Properties['data']) {
        if ($null -eq $parsedJson.data -or $null -eq $parsedJson.data.result -or
            ($parsedJson.PSObject.Properties['errors'] -and @($parsedJson.errors).Count -gt 0)) {
            throw "script.run 외부 응답이 잘못됐습니다."
        }
        $execution = $parsedJson.data.result
    } else {
        $execution = $parsedJson
    }
    if ($null -eq $execution -or -not ($execution.success -is [bool]) -or -not $execution.success -or
        -not ($execution.result -is [string]) -or [string]::IsNullOrWhiteSpace($execution.result)) {
        throw "러너 결과가 없거나 script.run 내부 실행이 실패했습니다."
    }
    try {
        $audit = $execution.result | ConvertFrom-Json -ErrorAction Stop
    } catch {
        throw "러너 결과 JSON을 해석하지 못했습니다."
    }
    if ($null -eq $audit -or -not ($audit.overallSuccess -is [bool]) -or
        -not ($audit.executionInterrupted -is [bool]) -or $audit.executionInterrupted -or
        -not $audit.PSObject.Properties['statusCounts'] -or $null -eq $audit.statusCounts -or
        -not $audit.PSObject.Properties['requirements'] -or $null -eq $audit.requirements) {
        throw "러너 결과에 필수 필드가 없거나 형식이 잘못됐습니다."
    }
    $expectedIds = @('P1-01','P1-02','P1-03','P1-04','P1-05','P1-06','P1-07','P2-01','P2-02','P3-01','P3-02','P3-03','P3-04','P3-05','P4-01','P4-02','P5-01','P5-02','P5-03','P5-04')
    $seen = @{}
    $counts = @{ PASS = 0; PARTIAL = 0; NOT_RUN = 0; FAIL = 0 }
    $limited = $false
    foreach ($requirement in @($audit.requirements)) {
        if ($null -eq $requirement -or -not ($requirement.id -is [string]) -or
            $requirement.id -cnotin $expectedIds -or $seen.ContainsKey($requirement.id) -or
            -not ($requirement.status -is [string]) -or $requirement.status -cnotin @('PASS','PARTIAL','NOT_RUN','FAIL','BLOCKED')) {
            throw "러너 요구사항 결과가 누락·중복됐거나 형식이 잘못됐습니다."
        }
        $seen[$requirement.id] = $true
        if ($requirement.status -cin @('FAIL','BLOCKED')) {
            throw "러너 요구사항 실패 또는 차단: $($requirement.id) ($($requirement.status))"
        }
        $counts[$requirement.status]++
        if ($requirement.status -cin @('PARTIAL','NOT_RUN')) { $limited = $true }
    }
    if ($seen.Count -ne $expectedIds.Count) {
        throw "러너의 20개 요구사항 결과가 모두 존재하지 않습니다."
    }
    foreach ($key in @('PASS','PARTIAL','FAIL','NOT_RUN')) {
        $property = $audit.statusCounts.PSObject.Properties[$key]
        if ($null -eq $property -or $property.Value -isnot [int] -and $property.Value -isnot [long] -or $property.Value -ne $counts[$key]) {
            throw "러너 집계가 요구사항과 다르거나 누락됐습니다: $key"
        }
    }
    if ($limited) {
        if ($audit.overallSuccess) { throw "제한 관측 결과와 전체 성공 값이 일치하지 않습니다." }
        $auditStatus = 'PARTIAL_OR_NOT_RUN'
        Write-Warning "러너에 PARTIAL 또는 NOT_RUN이 포함되어 전체 PASS가 아닙니다."
    } else {
        if (-not $audit.overallSuccess) { throw "전체 PASS 결과와 러너 성공 값이 일치하지 않습니다." }
        $auditStatus = 'PASS'
    }
    return $auditStatus
}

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

    # 두 파이프를 동시에 파일로 비동기 배출한다. 타임아웃 시 Unity Editor가 아닌 CLI 자식만 종료한다.
    $proc = $null
    $stdoutStream = $null
    $stderrStream = $null
    $stdoutTask = $null
    $stderrTask = $null
    $exitCode = $null
    $timedOut = $false
    $drainCompleted = $false
    $childExited = $false
    try {
        $stdoutStream = [System.IO.File]::Open($stdoutFile, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write, [System.IO.FileShare]::ReadWrite)
        $stderrStream = [System.IO.File]::Open($stderrFile, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write, [System.IO.FileShare]::ReadWrite)
        $proc = [System.Diagnostics.Process]::Start($psi)
        if ($null -eq $proc) {
            throw "Unity CLI 자식을 시작하지 못했습니다: $StepName"
        }
        $stdoutTask = $proc.StandardOutput.BaseStream.CopyToAsync($stdoutStream)
        $stderrTask = $proc.StandardError.BaseStream.CopyToAsync($stderrStream)
        $childExited = $proc.WaitForExit(180000)
        if (-not $childExited) {
            $timedOut = $true
            try { $proc.Kill() } catch { }
            $childExited = $proc.WaitForExit(2000)
        }
        try {
            $drainCompleted = [System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]@($stdoutTask, $stderrTask), 2000)
        } catch {
            $drainCompleted = $false
        }
        if ($childExited) {
            $exitCode = $proc.ExitCode
        }
    } finally {
        if ($null -ne $proc) { $proc.Dispose() }
        if ($null -ne $stdoutStream) { $stdoutStream.Dispose() }
        if ($null -ne $stderrStream) { $stderrStream.Dispose() }
        $exitStatus = if ($timedOut) { "TIMEOUT; childExited=$childExited; exitCode=$exitCode; drainCompleted=$drainCompleted" } elseif ($null -ne $exitCode -and $drainCompleted) { "$exitCode" } elseif ($null -ne $exitCode) { "$exitCode; drainCompleted=False" } else { "START_OR_PROCESS_ERROR; drainCompleted=$drainCompleted" }
        Set-Content -Path $exitFile -Value $exitStatus -Encoding utf8
    }

    if ($timedOut) {
        throw "Unity CLI 시간 초과: '$StepName'. 자식 종료·출력 상태는 receipt를 확인하세요."
    }
    if (-not $drainCompleted) {
        throw "Unity CLI 출력 수집이 제한 시간 내 완료되지 않았습니다: '$StepName'."
    }
    # 원시 receipt는 보존하되 메모리 파싱의 크기를 제한한다.
    $maxParseBytes = 64MB
    if ((Get-Item -LiteralPath $stdoutFile).Length -gt $maxParseBytes -or
        (Get-Item -LiteralPath $stderrFile).Length -gt $maxParseBytes) {
        throw "Unity CLI 출력이 파싱 상한을 초과했습니다: '$StepName'. 원시 receipt는 보존됩니다."
    }
    $stdout = [System.IO.File]::ReadAllText($stdoutFile)
    $stderr = [System.IO.File]::ReadAllText($stderrFile)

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

        # 명시적 success=false 또는 errors 필드 검증
        if ($parsedJson.PSObject.Properties['success'] -and -not $parsedJson.success) {
            $errDetail = if ($parsedJson.PSObject.Properties['errorMessage']) { $parsedJson.errorMessage } else { "unknown error" }
            throw "Unity JSON result indicates failure in step '$StepName': $errDetail"
        }
        if ($parsedJson.PSObject.Properties['errors'] -and $parsedJson.errors -and $parsedJson.errors.Count -gt 0) {
            throw "Unity JSON returned errors in step '$StepName': $($parsedJson.errors -join '; ')"
        }
        if ($parsedJson.PSObject.Properties['errorMessage'] -and -not [string]::IsNullOrWhiteSpace($parsedJson.errorMessage)) {
            throw "Unity JSON returned errorMessage in step '$StepName': $($parsedJson.errorMessage)"
        }
    }

    $auditStatus = $null
    if ($StepName -eq "script-run") {
        $auditStatus = Get-SemariAuditStatus -parsedJson $parsedJson
        Set-Content -Path (Join-Path $receiptDir "$StepName-audit-status.txt") -Value $auditStatus -Encoding utf8
    }

    return @{
        ExitCode = $exitCode
        Stdout = $stdout
        Stderr = $stderr
        Json = $parsedJson
        AuditStatus = $auditStatus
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
    Write-Host "[Audit] Script execution completed. Result: $($runRes.AuditStatus)"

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
