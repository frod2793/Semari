<#
.SYNOPSIS
    [기능]: libdatachannel v0.24.6 및 MbedTLS 3.6.5 공식 소스를 scratch에서 x64 Release /MD로 standalone 빌드하고,
            PE/export/ABI를 검증한 후 Unity 플러그인 디렉터리로 복사하는 재현 스크립트.
    [작성자]: 윤승종
#>

[CmdletBinding()]
param(
    [string]$ScratchRoot = "E:\Unity_workSpace\BuildArtifacts\semari-native-windows-20261101",
    [string]$ProjectRoot = "E:\Unity_workSpace\Projects\GW_Devpirot",
    [int]$Parallel = 4,
    [bool]$AllowOverwriteDifferentDll = $false
)

$ErrorActionPreference = "Stop"

Write-Host "[BuildSemariWindowsNativeSdk] Windows x64 Native SDK 재현 빌드 시작..."
Write-Host "[BuildSemariWindowsNativeSdk] ScratchRoot: $ScratchRoot"
Write-Host "[BuildSemariWindowsNativeSdk] ProjectRoot: $ProjectRoot"

# 0. 경로 유효성 및 프로젝트 외부 격리 검증 (Canonical)
if (-not [System.IO.Path]::IsPathRooted($ScratchRoot)) {
    throw "[BuildSemariWindowsNativeSdk] ScratchRoot는 절대경로여야 합니다: $ScratchRoot"
}
if (-not [System.IO.Path]::IsPathRooted($ProjectRoot)) {
    throw "[BuildSemariWindowsNativeSdk] ProjectRoot는 절대경로여야 합니다: $ProjectRoot"
}

$canonicalScratch = [System.IO.Path]::GetFullPath($ScratchRoot).TrimEnd([char]'\', [char]'/')
$canonicalProject = [System.IO.Path]::GetFullPath($ProjectRoot).TrimEnd([char]'\', [char]'/')
$projectPrefixWithSep = $canonicalProject + [System.IO.Path]::DirectorySeparatorChar

if ($canonicalScratch.Equals($canonicalProject, [System.StringComparison]::OrdinalIgnoreCase) -or
    $canonicalScratch.StartsWith($projectPrefixWithSep, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "[BuildSemariWindowsNativeSdk] ScratchRoot는 반드시 ProjectRoot 외부에 위치해야 합니다: $ScratchRoot"
}

$expectedProjectVersion = Join-Path $ProjectRoot "ProjectSettings\ProjectVersion.txt"
if (-not (Test-Path $expectedProjectVersion)) {
    throw "[BuildSemariWindowsNativeSdk] 유효한 Unity 프로젝트 루트가 아닙니다: $ProjectRoot"
}

# 1. 도구 경로 설정 및 검증
$vsInstallPath = "C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools"
$vcvars64 = Join-Path $vsInstallPath "VC\Auxiliary\Build\vcvars64.bat"
$cmakePath = Join-Path $vsInstallPath "Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe"
$ninjaPath = Join-Path $vsInstallPath "Common7\IDE\CommonExtensions\Microsoft\CMake\Ninja\ninja.exe"
$msvcBinDir = Join-Path $vsInstallPath "VC\Tools\MSVC\14.50.35717\bin\Hostx64\x64"
$clPath = Join-Path $msvcBinDir "cl.exe"
$dumpbinPath = Join-Path $msvcBinDir "dumpbin.exe"

if (-not (Test-Path $vcvars64)) { throw "[BuildSemariWindowsNativeSdk] vcvars64.bat 없음: $vcvars64" }
if (-not (Test-Path $cmakePath)) { throw "[BuildSemariWindowsNativeSdk] cmake.exe 없음: $cmakePath" }
if (-not (Test-Path $ninjaPath)) { throw "[BuildSemariWindowsNativeSdk] ninja.exe 없음: $ninjaPath" }
if (-not (Test-Path $clPath)) { throw "[BuildSemariWindowsNativeSdk] cl.exe 없음: $clPath" }
if (-not (Test-Path $dumpbinPath)) { throw "[BuildSemariWindowsNativeSdk] dumpbin.exe 없음: $dumpbinPath" }

# MSVC 환경변수 로드 (시크릿 유출 방지: 필요한 빌드 환경 키만 메모리에 필터링 적용)
Write-Host "[BuildSemariWindowsNativeSdk] vcvars64.bat 환경 로드 중..."
$allowedEnvKeys = @("PATH", "INCLUDE", "LIB", "LIBPATH", "WindowsSdkDir", "WindowsSDKVersion", "VCToolsInstallDir")
$vcvarsCmd = "`"$vcvars64`" >nul 2>&1 && set"
$vcvarsOutput = & cmd.exe /c $vcvarsCmd
if ($LASTEXITCODE -ne 0) {
    throw "[BuildSemariWindowsNativeSdk] vcvars64.bat 실행 실패 (exit code: $LASTEXITCODE)"
}

foreach ($line in $vcvarsOutput) {
    if ($line) {
        $idx = $line.IndexOf('=')
        if ($idx -gt 0) {
            $k = $line.Substring(0, $idx)
            $v = $line.Substring($idx + 1)
            if ($allowedEnvKeys -contains $k -or $k.StartsWith("VS", [System.StringComparison]::OrdinalIgnoreCase) -or $k.StartsWith("WindowsSDK", [System.StringComparison]::OrdinalIgnoreCase)) {
                [System.Environment]::SetEnvironmentVariable($k, $v, [System.EnvironmentVariableTarget]::Process)
            }
        }
    }
}

$ninjaDir = Split-Path $ninjaPath
$cmakeDir = Split-Path $cmakePath
$env:PATH = "$ninjaDir;$cmakeDir;$msvcBinDir;$env:PATH"

# 2. scratch 디렉터리 준비
if (-not (Test-Path $ScratchRoot)) {
    New-Item -ItemType Directory -Path $ScratchRoot -Force | Out-Null
}
$logDir = Join-Path (Join-Path $ScratchRoot "logs") ([guid]::NewGuid().ToString("N"))
if (-not (Test-Path $logDir)) {
    New-Item -ItemType Directory -Path $logDir -Force | Out-Null
}

$commandsLog = Join-Path $ScratchRoot "commands.jsonl"
function Log-CommandExecution {
    param([string]$name, [string]$cmd, [int]$exitCode, [string]$logFile, [double]$durationSeconds)
    $entry = [ordered]@{
        name = $name
        command = $cmd
        exit_code = $exitCode
        log = $logFile
        duration_seconds = [math]::Round($durationSeconds, 3)
        timestamp = [System.DateTime]::UtcNow.ToString("o")
    }
    $json = $entry | ConvertTo-Json -Compress
    Add-Content -Path $commandsLog -Value $json -Encoding UTF8
}

function Stop-ProcessTree {
    param([int]$pidToKill)
    try {
        Start-Process -FilePath "taskkill.exe" -ArgumentList "/PID", $pidToKill, "/T", "/F" -NoNewWindow -Wait -ErrorAction SilentlyContinue | Out-Null
    } catch {}
}

function Run-ProcessWithLog {
    param(
        [string]$name,
        [string]$commandLine,
        [string]$logPath,
        [int]$timeoutSeconds = 180
    )
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    
    $timestampHeader = "`n=== [$([System.DateTime]::UtcNow.ToString('o'))] Run: $name ===`nCommand: $commandLine`n"
    [System.IO.File]::AppendAllText($logPath, $timestampHeader, [System.Text.Encoding]::UTF8)

    # scratch 디렉터리 내부에 고유 임시 .cmd 생성 (BOM 없는 UTF-8로 cmd.exe 첫줄 파싱오류 방지 및 한글경로 chcp 65001 보존)
    $tmpDir = Join-Path $ScratchRoot "tmp"
    if (-not (Test-Path $tmpDir)) {
        New-Item -ItemType Directory -Path $tmpDir -Force | Out-Null
    }
    $randomName = "exec_" + [System.IO.Path]::GetRandomFileName() + ".cmd"
    $tempScript = Join-Path $tmpDir $randomName
    $cmdContent = "@echo off`r`nchcp 65001 >nul`r`n$commandLine`r`n"
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($tempScript, $cmdContent, $utf8NoBom)

    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = "cmd.exe"
    $psi.Arguments = "/d /c `"$tempScript`""
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true

    $proc = New-Object System.Diagnostics.Process
    $proc.StartInfo = $psi
    
    [void]$proc.Start()
    $pidToKill = $proc.Id

    # PowerShell background thread callback 대신 StreamReader.ReadToEndAsync Task 활용
    $stdoutTask = $proc.StandardOutput.ReadToEndAsync()
    $stderrTask = $proc.StandardError.ReadToEndAsync()

    $completed = $proc.WaitForExit($timeoutSeconds * 1000)
    $sw.Stop()

    if (-not $completed) {
        Stop-ProcessTree -pidToKill $pidToKill
        try { $proc.Kill() } catch {}
        Remove-Item -Path $tempScript -Force -ErrorAction SilentlyContinue
        $timeoutMsg = "[BuildSemariWindowsNativeSdk] $name 타임아웃 ($timeoutSeconds 초 초과 강제종료)"
        [System.IO.File]::AppendAllText($logPath, "`n" + $timeoutMsg, [System.Text.Encoding]::UTF8)
        Log-CommandExecution -name $name -cmd $commandLine -exitCode -999 -logFile $logPath -durationSeconds $sw.Elapsed.TotalSeconds
        throw $timeoutMsg
    }

    $stdoutText = $stdoutTask.GetAwaiter().GetResult()
    $stderrText = $stderrTask.GetAwaiter().GetResult()

    $exitCode = $proc.ExitCode
    Remove-Item -Path $tempScript -Force -ErrorAction SilentlyContinue

    $combinedOutput = ""
    if (-not [string]::IsNullOrEmpty($stdoutText)) { $combinedOutput += $stdoutText + "`n" }
    if (-not [string]::IsNullOrEmpty($stderrText)) { $combinedOutput += $stderrText + "`n" }
    [System.IO.File]::AppendAllText($logPath, $combinedOutput, [System.Text.Encoding]::UTF8)

    Log-CommandExecution -name $name -cmd $commandLine -exitCode $exitCode -logFile $logPath -durationSeconds $sw.Elapsed.TotalSeconds

    if ($exitCode -ne 0) {
        $logTail = if (Test-Path $logPath) { Get-Content $logPath -Tail 20 | Out-String } else { "" }
        throw "[BuildSemariWindowsNativeSdk] $name 실행 실패 (exit code: $exitCode). 로그: $logPath`n$logTail"
    }
}

# 3. 소스 코드 확보 및 revision 대조
$expectedSdkCommit = "6b1e2e620f1e37f0eafeee702eaea0043cb305fd"
$expectedTlsCommit = "e185d7fd85499c8ce5ca2a54f5cf8fe7dbe3f8df"

$sdkSourceDir = Join-Path $ScratchRoot "libdatachannel"
if (-not (Test-Path $sdkSourceDir)) {
    Write-Host "[BuildSemariWindowsNativeSdk] libdatachannel v0.24.6 cloning..."
    & git clone --branch v0.24.6 --depth 1 --recurse-submodules https://github.com/paullouisageneau/libdatachannel.git $sdkSourceDir
    if ($LASTEXITCODE -ne 0) { throw "[BuildSemariWindowsNativeSdk] libdatachannel clone 실패" }
}

$tlsSourceDir = Join-Path $ScratchRoot "mbedtls"
if (-not (Test-Path $tlsSourceDir)) {
    Write-Host "[BuildSemariWindowsNativeSdk] mbedtls mbedtls-3.6.5 cloning..."
    & git clone --branch mbedtls-3.6.5 --depth 1 --recurse-submodules https://github.com/Mbed-TLS/mbedtls.git $tlsSourceDir
    if ($LASTEXITCODE -ne 0) { throw "[BuildSemariWindowsNativeSdk] mbedtls clone 실패" }
}

# revision 및 clean status 엄격 검증 (fail closed)
Push-Location $sdkSourceDir
$rawSdkCommit = git rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw "[BuildSemariWindowsNativeSdk] rawSdkCommit Git 명령 실패 (종료 코드: $LASTEXITCODE)" }
$actualSdkCommit = "$rawSdkCommit".Trim()
$rawSdkStatus = git status --porcelain
if ($LASTEXITCODE -ne 0) { throw "[BuildSemariWindowsNativeSdk] rawSdkStatus Git 명령 실패 (종료 코드: $LASTEXITCODE)" }
$sdkStatus = "$rawSdkStatus".Trim()
$sdkSubmoduleStatus = (git submodule status --recursive)
if ($LASTEXITCODE -ne 0) { throw "[BuildSemariWindowsNativeSdk] sdkSubmoduleStatus Git 명령 실패 (종료 코드: $LASTEXITCODE)" }
Pop-Location

Push-Location $tlsSourceDir
$rawTlsCommit = git rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw "[BuildSemariWindowsNativeSdk] rawTlsCommit Git 명령 실패 (종료 코드: $LASTEXITCODE)" }
$actualTlsCommit = "$rawTlsCommit".Trim()
$rawTlsStatus = git status --porcelain
if ($LASTEXITCODE -ne 0) { throw "[BuildSemariWindowsNativeSdk] rawTlsStatus Git 명령 실패 (종료 코드: $LASTEXITCODE)" }
$tlsStatus = "$rawTlsStatus".Trim()
$tlsSubmoduleStatus = (git submodule status --recursive)
if ($LASTEXITCODE -ne 0) { throw "[BuildSemariWindowsNativeSdk] tlsSubmoduleStatus Git 명령 실패 (종료 코드: $LASTEXITCODE)" }
Pop-Location

Write-Host "[BuildSemariWindowsNativeSdk] libdatachannel HEAD: $actualSdkCommit"
Write-Host "[BuildSemariWindowsNativeSdk] mbedtls HEAD: $actualTlsCommit"

if ($actualSdkCommit -ne $expectedSdkCommit) {
    throw "[BuildSemariWindowsNativeSdk] libdatachannel 커밋 불일치! 기대: $expectedSdkCommit, 실제: $actualSdkCommit"
}
if ($actualTlsCommit -ne $expectedTlsCommit) {
    throw "[BuildSemariWindowsNativeSdk] mbedtls 커밋 불일치! 기대: $expectedTlsCommit, 실제: $actualTlsCommit"
}
if ($sdkStatus -ne "") {
    throw "[BuildSemariWindowsNativeSdk] libdatachannel 소스에 임의 변경사항이 감지되었습니다: $sdkStatus"
}
if ($tlsStatus -ne "") {
    throw "[BuildSemariWindowsNativeSdk] mbedtls 소스에 임의 변경사항이 감지되었습니다: $tlsStatus"
}

# 서브모듈 checkout 정합성 검증: -, +, U 접두사 거절
foreach ($sub in $sdkSubmoduleStatus) {
    $t = "$sub".Trim()
    if ($t.Length -gt 0) {
        $c = $t.Substring(0, 1)
        if ($c -eq '-' -or $c -eq '+' -or $c -eq 'U') {
            throw "[BuildSemariWindowsNativeSdk] libdatachannel 서브모듈 상태 비정상: $t"
        }
    }
}
foreach ($sub in $tlsSubmoduleStatus) {
    $t = "$sub".Trim()
    if ($t.Length -gt 0) {
        $c = $t.Substring(0, 1)
        if ($c -eq '-' -or $c -eq '+' -or $c -eq 'U') {
            throw "[BuildSemariWindowsNativeSdk] mbedtls 서브모듈 상태 비정상: $t"
        }
    }
}

Write-Host "[BuildSemariWindowsNativeSdk] [검증 통과] 소스 커밋, clean 상태 및 서브모듈 일치 확인"

# 4. MbedTLS 정적 x64 빌드 및 install
$tlsBuildDir = Join-Path $ScratchRoot "tls-build"
$tlsInstallDir = Join-Path $ScratchRoot "tls-install"

$tlsConfigLog = Join-Path $logDir "tls-configure.log"
$tlsBuildLog = Join-Path $logDir "tls-build.log"
$tlsInstallLog = Join-Path $logDir "tls-install.log"

Write-Host "[BuildSemariWindowsNativeSdk] MbedTLS configure 중..."
$tlsConfigCmd = "`"$cmakePath`" -S `"$tlsSourceDir`" -B `"$tlsBuildDir`" -G Ninja -DCMAKE_MAKE_PROGRAM=`"$ninjaPath`" -DCMAKE_BUILD_TYPE=Release -DCMAKE_POLICY_VERSION_MINIMUM=3.5 -DCMAKE_POLICY_DEFAULT_CMP0091=NEW -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreadedDLL -DENABLE_PROGRAMS=OFF -DENABLE_TESTING=OFF -DUSE_STATIC_MBEDTLS_LIBRARY=ON -DUSE_SHARED_MBEDTLS_LIBRARY=OFF -DCMAKE_C_FLAGS=/DMBEDTLS_SSL_DTLS_SRTP -DCMAKE_INSTALL_PREFIX=`"$tlsInstallDir`""
Run-ProcessWithLog -name "tls-configure" -commandLine $tlsConfigCmd -logPath $tlsConfigLog

Write-Host "[BuildSemariWindowsNativeSdk] MbedTLS build 중..."
$tlsBuildCmd = "`"$cmakePath`" --build `"$tlsBuildDir`" --parallel $Parallel"
Run-ProcessWithLog -name "tls-build" -commandLine $tlsBuildCmd -logPath $tlsBuildLog

Write-Host "[BuildSemariWindowsNativeSdk] MbedTLS install 중..."
$tlsInstallCmd = "`"$cmakePath`" --install `"$tlsBuildDir`""
Run-ProcessWithLog -name "tls-install" -commandLine $tlsInstallCmd -logPath $tlsInstallLog

# 정적 라이브러리 파일 경로 확인
$mbedtlsLib = Join-Path $tlsInstallDir "lib\mbedtls.lib"
$mbedcryptoLib = Join-Path $tlsInstallDir "lib\mbedcrypto.lib"
$mbedx509Lib = Join-Path $tlsInstallDir "lib\mbedx509.lib"
$mbedInclude = Join-Path $tlsInstallDir "include"

if (-not (Test-Path $mbedtlsLib)) { throw "[BuildSemariWindowsNativeSdk] mbedtls.lib 없음: $mbedtlsLib" }
if (-not (Test-Path $mbedcryptoLib)) { throw "[BuildSemariWindowsNativeSdk] mbedcrypto.lib 없음: $mbedcryptoLib" }
if (-not (Test-Path $mbedx509Lib)) { throw "[BuildSemariWindowsNativeSdk] mbedx509.lib 없음: $mbedx509Lib" }

# 5. libdatachannel x64 DLL 빌드
$sdkBuildDir = Join-Path $ScratchRoot "sdk-build"
$sdkConfigLog = Join-Path $logDir "sdk-configure.log"
$sdkBuildLog = Join-Path $logDir "sdk-build.log"

Write-Host "[BuildSemariWindowsNativeSdk] libdatachannel configure 중..."
$sdkConfigCmd = "`"$cmakePath`" -S `"$sdkSourceDir`" -B `"$sdkBuildDir`" -G Ninja -DCMAKE_MAKE_PROGRAM=`"$ninjaPath`" -DCMAKE_BUILD_TYPE=Release -DCMAKE_POLICY_VERSION_MINIMUM=3.5 -DCMAKE_POLICY_DEFAULT_CMP0091=NEW -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreadedDLL -DBUILD_SHARED_LIBS=ON -DBUILD_SHARED_DEPS_LIBS=OFF -DNO_MEDIA=ON -DNO_WEBSOCKET=ON -DNO_EXAMPLES=ON -DNO_TESTS=ON -DCAPI_STDCALL=OFF -DUSE_MBEDTLS=ON -DUSE_GNUTLS=OFF -DUSE_NICE=OFF -DPREFER_SYSTEM_LIB=OFF -DCMAKE_CXX_FLAGS=/DMBEDTLS_SSL_DTLS_SRTP -DMbedTLS_INCLUDE_DIR=`"$mbedInclude`" -DMbedTLS_LIBRARY=`"$mbedtlsLib`" -DMbedCrypto_LIBRARY=`"$mbedcryptoLib`" -DMbedX509_LIBRARY=`"$mbedx509Lib`""
Run-ProcessWithLog -name "sdk-configure" -commandLine $sdkConfigCmd -logPath $sdkConfigLog

Write-Host "[BuildSemariWindowsNativeSdk] libdatachannel build 중..."
$sdkBuildCmd = "`"$cmakePath`" --build `"$sdkBuildDir`" --parallel $Parallel"
Run-ProcessWithLog -name "sdk-build" -commandLine $sdkBuildCmd -logPath $sdkBuildLog

$dllSourcePath = Join-Path $sdkBuildDir "datachannel.dll"
if (-not (Test-Path $dllSourcePath)) {
    $foundDll = Get-ChildItem -Path $sdkBuildDir -Filter "datachannel.dll" -Recurse | Select-Object -First 1 -ExpandProperty FullName
    if ($foundDll) { $dllSourcePath = $foundDll }
    else { throw "[BuildSemariWindowsNativeSdk] datachannel.dll 산출물 없음" }
}
Write-Host "[BuildSemariWindowsNativeSdk] 산출된 DLL: $dllSourcePath"

# 6. dumpbin 헤더, export, 의존성 검증
$headersLog = Join-Path $logDir "dumpbin-headers.log"
$exportsLog = Join-Path $logDir "dumpbin-exports.log"
$dependentsLog = Join-Path $logDir "dumpbin-dependents.log"

Run-ProcessWithLog -name "dumpbin-headers" -commandLine "`"$dumpbinPath`" /headers `"$dllSourcePath`"" -logPath $headersLog
Run-ProcessWithLog -name "dumpbin-exports" -commandLine "`"$dumpbinPath`" /exports `"$dllSourcePath`"" -logPath $exportsLog
Run-ProcessWithLog -name "dumpbin-dependents" -commandLine "`"$dumpbinPath`" /dependents `"$dllSourcePath`"" -logPath $dependentsLog

# Header 검증 (x64)
$headersText = [System.IO.File]::ReadAllText($headersLog)
if ($headersText -notmatch "8664 machine \(x64\)") {
    throw "[BuildSemariWindowsNativeSdk] PE 아키텍처가 x64가 아닙니다"
}
Write-Host "[BuildSemariWindowsNativeSdk] [검증 통과] PE 아키텍처: x64"

# Exports 검증 (LibDataChannelApi.cs에서 동적 추출된 44개 CAPI 심볼)
$apiSourcePath = Join-Path $ProjectRoot "Assets\_Game\Semari\Scripts\Adapters\P2P\Rtc\Native\LibDataChannelApi.cs"
if (-not (Test-Path $apiSourcePath)) {
    throw "[BuildSemariWindowsNativeSdk] LibDataChannelApi.cs를 찾을 수 없습니다: $apiSourcePath"
}

$requiredSymbols = Get-Content $apiSourcePath | ForEach-Object {
    if ($_ -match 'public\s+static\s+extern\s+[^\s]+\s+([A-Za-z0-9_]+)\s*\(') {
        $matches[1]
    }
} | Sort-Object -Unique

Write-Host "[BuildSemariWindowsNativeSdk] C# DllImport 추출 심볼 수: $($requiredSymbols.Count)"

$exportsText = [System.IO.File]::ReadAllText($exportsLog)
$missingSymbols = @()
foreach ($sym in $requiredSymbols) {
    if ($exportsText -notmatch "\b$sym\b") {
        $missingSymbols += $sym
    }
}
if ($missingSymbols.Count -gt 0) {
    $missingList = $missingSymbols -join ', '
    throw "[BuildSemariWindowsNativeSdk] 누락된 CAPI export 심볼: $missingList"
}
Write-Host "[BuildSemariWindowsNativeSdk] [검증 통과] $($requiredSymbols.Count)개 CAPI export 심볼 전수 일치 확인"

# Dependents 검증 (동적 mbedtls, mbedcrypto, mbedx509, libssl, libcrypto, juice, usrsctp 없음)
$dependentsText = [System.IO.File]::ReadAllText($dependentsLog)
if ($dependentsText -match "(?i)(mbedtls|mbedcrypto|mbedx509|libssl|libcrypto|juice|usrsctp)\.dll") {
    throw "[BuildSemariWindowsNativeSdk] 금지된 외부 동적 의존성이 검출되었습니다!"
}

# 실제 의존하는 런타임 DLL 목록 추출 및 로깅 (self 파일인 datachannel.dll 제외)
$matchedDlls = [regex]::Matches($dependentsText, "([A-Za-z0-9_\-\.]+\.dll)", [System.Text.RegularExpressions.RegexOptions]::IgnoreCase) | ForEach-Object { $_.Value } | Where-Object { $_ -ne "datachannel.dll" } | Sort-Object -Unique
Write-Host "[BuildSemariWindowsNativeSdk] [검증 통과] 내부 컴포넌트 정적 링크 확인. 감지된 런타임 DLL: $($matchedDlls -join ', ')"

# 7. ABI compile-only static_assert 검증 (39항목 구조체/오프셋 + C bool 1개)
$abiSourcePath = Join-Path $ScratchRoot "abi-static.cpp"
$abiLines = @(
    '#include <rtc/rtc.h>',
    '#include <cstddef>',
    '#include <type_traits>',
    '// 1. C bool 1바이트',
    'static_assert(sizeof(bool) == 1, "C bool size mismatch");',
    '',
    '// 2. 구조체 크기 4개',
    'static_assert(sizeof(rtcConfiguration) == 56, "rtcConfiguration size must be 56 bytes");',
    'static_assert(sizeof(rtcReliability) == 12, "rtcReliability size must be 12 bytes");',
    'static_assert(sizeof(rtcDataChannelInit) == 32, "rtcDataChannelInit size must be 32 bytes");',
    'static_assert(sizeof(rtcSctpSettings) == 48, "rtcSctpSettings size must be 48 bytes");',
    '',
    '// 3. rtcConfiguration 오프셋 14개',
    'static_assert(offsetof(rtcConfiguration, iceServers) == 0, "offset iceServers");',
    'static_assert(offsetof(rtcConfiguration, iceServersCount) == 8, "offset iceServersCount");',
    'static_assert(offsetof(rtcConfiguration, proxyServer) == 16, "offset proxyServer");',
    'static_assert(offsetof(rtcConfiguration, bindAddress) == 24, "offset bindAddress");',
    'static_assert(offsetof(rtcConfiguration, certificateType) == 32, "offset certificateType");',
    'static_assert(offsetof(rtcConfiguration, iceTransportPolicy) == 36, "offset iceTransportPolicy");',
    'static_assert(offsetof(rtcConfiguration, enableIceTcp) == 40, "offset enableIceTcp");',
    'static_assert(offsetof(rtcConfiguration, enableIceUdpMux) == 41, "offset enableIceUdpMux");',
    'static_assert(offsetof(rtcConfiguration, disableAutoNegotiation) == 42, "offset disableAutoNegotiation");',
    'static_assert(offsetof(rtcConfiguration, forceMediaTransport) == 43, "offset forceMediaTransport");',
    'static_assert(offsetof(rtcConfiguration, portRangeBegin) == 44, "offset portRangeBegin");',
    'static_assert(offsetof(rtcConfiguration, portRangeEnd) == 46, "offset portRangeEnd");',
    'static_assert(offsetof(rtcConfiguration, mtu) == 48, "offset mtu");',
    'static_assert(offsetof(rtcConfiguration, maxMessageSize) == 52, "offset maxMessageSize");',
    '',
    '// 4. rtcReliability 오프셋 4개',
    'static_assert(offsetof(rtcReliability, unordered) == 0, "offset unordered");',
    'static_assert(offsetof(rtcReliability, unreliable) == 1, "offset unreliable");',
    'static_assert(offsetof(rtcReliability, maxPacketLifeTime) == 4, "offset maxPacketLifeTime");',
    'static_assert(offsetof(rtcReliability, maxRetransmits) == 8, "offset maxRetransmits");',
    '',
    '// 5. rtcDataChannelInit 오프셋 5개',
    'static_assert(offsetof(rtcDataChannelInit, reliability) == 0, "offset reliability");',
    'static_assert(offsetof(rtcDataChannelInit, protocol) == 16, "offset protocol");',
    'static_assert(offsetof(rtcDataChannelInit, negotiated) == 24, "offset negotiated");',
    'static_assert(offsetof(rtcDataChannelInit, manualStream) == 25, "offset manualStream");',
    'static_assert(offsetof(rtcDataChannelInit, stream) == 26, "offset stream");',
    '',
    '// 6. rtcSctpSettings 오프셋 12개 (LibDataChannelApi.cs 및 rtc.h 1:1 일치)',
    'static_assert(offsetof(rtcSctpSettings, recvBufferSize) == 0, "offset recvBufferSize");',
    'static_assert(offsetof(rtcSctpSettings, sendBufferSize) == 4, "offset sendBufferSize");',
    'static_assert(offsetof(rtcSctpSettings, maxChunksOnQueue) == 8, "offset maxChunksOnQueue");',
    'static_assert(offsetof(rtcSctpSettings, initialCongestionWindow) == 12, "offset initialCongestionWindow");',
    'static_assert(offsetof(rtcSctpSettings, maxBurst) == 16, "offset maxBurst");',
    'static_assert(offsetof(rtcSctpSettings, congestionControlModule) == 20, "offset congestionControlModule");',
    'static_assert(offsetof(rtcSctpSettings, delayedSackTimeMs) == 24, "offset delayedSackTimeMs");',
    'static_assert(offsetof(rtcSctpSettings, minRetransmitTimeoutMs) == 28, "offset minRetransmitTimeoutMs");',
    'static_assert(offsetof(rtcSctpSettings, maxRetransmitTimeoutMs) == 32, "offset maxRetransmitTimeoutMs");',
    'static_assert(offsetof(rtcSctpSettings, initialRetransmitTimeoutMs) == 36, "offset initialRetransmitTimeoutMs");',
    'static_assert(offsetof(rtcSctpSettings, maxRetransmitAttempts) == 40, "offset maxRetransmitAttempts");',
    'static_assert(offsetof(rtcSctpSettings, heartbeatIntervalMs) == 44, "offset heartbeatIntervalMs");',
    '',
    'int main() { return 0; }'
)
[System.IO.File]::WriteAllLines($abiSourcePath, $abiLines, [System.Text.Encoding]::UTF8)

$abiLog = Join-Path $logDir "abi-compile.log"
Write-Host "[BuildSemariWindowsNativeSdk] ABI static_assert 컴파일 검증 중..."
$abiCmd = "`"$clPath`" /std:c++17 /EHsc /c /I`"$sdkSourceDir\include`" `"$abiSourcePath`" /Fo`"$ScratchRoot\abi-static.obj`""
Run-ProcessWithLog -name "abi-compile" -commandLine $abiCmd -logPath $abiLog
Write-Host "[BuildSemariWindowsNativeSdk] [검증 통과] C bool 및 4개 구조체 크기(56/12/32/48)와 오프셋(35항목) 총 39항목 정적 검증 완료"

# 8. Unity 플러그인 폴더로 DLL 배치 및 해시 일치 확인
$targetPluginDir = Join-Path $ProjectRoot "Assets\_Game\Semari\Plugins\Windows\x86_64"
if (-not (Test-Path $targetPluginDir)) {
    New-Item -ItemType Directory -Path $targetPluginDir -Force | Out-Null
}

$targetDllPath = Join-Path $targetPluginDir "datachannel.dll"
$sourceSha = (Get-FileHash $dllSourcePath -Algorithm SHA256).Hash

if (Test-Path $targetDllPath) {
    $existingSha = (Get-FileHash $targetDllPath -Algorithm SHA256).Hash
    if ($existingSha -eq $sourceSha) {
        Write-Host "[BuildSemariWindowsNativeSdk] 대상 경로에 동일한 SHA256의 DLL이 이미 존재합니다. 복사를 건너뜁니다."
    } else {
        if (-not $AllowOverwriteDifferentDll) {
            throw "[BuildSemariWindowsNativeSdk] 대상 경로에 다른 SHA256의 DLL이 이미 존재합니다 ($existingSha). 덮어쓰기를 원하시면 -AllowOverwriteDifferentDll `$true를 지정하세요."
        }
        Write-Host "[BuildSemariWindowsNativeSdk] 기존 DLL 교체 중... ($existingSha -> $sourceSha)"
        Copy-Item -Path $dllSourcePath -Destination $targetDllPath -Force
    }
} else {
    Write-Host "[BuildSemariWindowsNativeSdk] 대상 경로로 신규 DLL 배치..."
    Copy-Item -Path $dllSourcePath -Destination $targetDllPath -Force
}

$targetSha = (Get-FileHash $targetDllPath -Algorithm SHA256).Hash
if ($sourceSha -ne $targetSha) {
    throw "[BuildSemariWindowsNativeSdk] DLL 복사본 해시 불일치 ($sourceSha vs $targetSha)"
}

# 9. 빌드 증거 manifest.json 생성
$manifestPath = Join-Path $ScratchRoot "manifest.json"
$manifest = [ordered]@{
    sdk_version = "v0.24.6"
    sdk_commit = $actualSdkCommit
    tls_version = "mbedtls-3.6.5"
    tls_commit = $actualTlsCommit
    dll_sha256 = $targetSha
    tools = [ordered]@{
        cl = ((cmd.exe /c "`"$clPath`" 2>&1") | Select-Object -First 1).Trim()
        cmake = ((cmd.exe /c "`"$cmakePath`" --version 2>&1") | Select-Object -First 1).Trim()
        ninja = ((cmd.exe /c "`"$ninjaPath`" --version 2>&1") | Select-Object -First 1).Trim()
        windows_sdk = "10.0.26100.0"
    }
    abi_checks = [ordered]@{
        c_bool_size = 1
        rtcConfiguration_size = 56
        rtcReliability_size = 12
        rtcDataChannelInit_size = 32
        rtcSctpSettings_size = 48
        offsets_verified_count = 35
    }
    exports_count = $requiredSymbols.Count
    dependents = $matchedDlls
    target_path = $targetDllPath
    created_at = [System.DateTime]::UtcNow.ToString("o")
}
$manifestJson = $manifest | ConvertTo-Json -Depth 5
[System.IO.File]::WriteAllText($manifestPath, $manifestJson, [System.Text.Encoding]::UTF8)

Write-Host "[BuildSemariWindowsNativeSdk] [완료] datachannel.dll 복사 완료 및 manifest 기록 완료"
Write-Host "[BuildSemariWindowsNativeSdk] SHA256: $targetSha"
Write-Host "[BuildSemariWindowsNativeSdk] 대상 경로: $targetDllPath"
Write-Host "[BuildSemariWindowsNativeSdk] Manifest: $manifestPath"
