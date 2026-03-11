<#
  DocHeaderValidator.ps1
  Simple validator for C# header documentation rules.
  - Checks for XML summary header in .cs files under game S.O.Es
  - Ensures [기능]: and [작성자]: exist
  - Validates 작성자 is 윤승종 (not Antigravity)
  - Ensures summary contains Korean text
#>

<#. PARAMETERS
- None (scans repo folders below)
#>

<# PREREQS
- PowerShell 5+ (default on Windows)
- ExecutionPolicy allows script execution
- Run from repo root
#>

$ErrorActionPreference = 'Continue'

${rootPaths} = @(
    'Assets/_Game/Scripts',
    'Assets/Scripts'
)

$results = @()

foreach ($root in $rootPaths) {
    if (-not (Test-Path $root)) { continue }
    $files = Get-ChildItem -Path $root -Recurse -Filter *.cs -ErrorAction SilentlyContinue
    foreach ($f in $files) {
        $path = $f.FullName
        $content = Get-Content -Raw -Path $path
        $start = $content.IndexOf('/// <summary>')
        $end = -1
        if ($start -ge 0) {
            $end = $content.IndexOf('/// </summary>', $start)
        }
        if ($start -lt 0 -or $end -lt 0) {
            $results += [pscustomobject]@{
                Path = $path
                Status = '❌ FAIL'
                Issue = '헤더 누락: XML <summary> 블록 미존재'
                Fix = '헤더: /// <summary> ... [기능]: ... [작성자]: ... </summary> 형태로 추가'
                }
            continue
        }
        $block = $content.Substring($start, $end - $start + '/// </summary>'.Length)
        $hasFunction = $block -match '\[기능\]:'
        $hasAuthor = $block -match '\[작성자\]:'
        $authorOk = $block -match '\[작성자\]\:\s*윤승종'
        $hasKorean = $block -match '[가-힣]'

        if (-not $hasFunction -or -not $hasAuthor -or -not $authorOk -or -not $hasKorean) {
            $issues = @()
            if (-not $hasFunction) { $issues += '[기능]: 누락' }
            if (-not $hasAuthor) { $issues += '[작성자]: 누락' }
            if (-not $authorOk) { $issues += '[작성자]: 이름 불일치(윤승종 필요)' }
            if (-not $hasKorean) { $issues += '설명: 한국어 미흡' }
            $issue = ($issues -join '; ')
            $fix = @()
            if (-not $hasFunction) { $fix += '헤더에 [기능]: 태그 추가' }
            if (-not $hasAuthor) { $fix += '헤더에 [작성자]: 윤승종으로 수정' }
            if (-not $authorOk) { $fix += '작성자 이름 고정 필요' }
            if (-not $hasKorean) { $fix += '한국어 설명 유지' }
            $results += [pscustomobject]@{ Path=$path; Status='❌ FAIL'; Issue=$issue; Fix= ($fix -join '; ') }
        } else {
            $results += [pscustomobject]@{ Path=$path; Status='✅ PASS'; Issue=''; Fix='-' }
        }
    }
}

# Output Markdown-formatted table for easy PR commentary
Write-Output "| 파일 경로 | 상태 | 이슈 | 해결 방법 |"
Write-Output "|-----------|------|------|-----------|"
foreach ($r in $results) {
    $line = "| $($r.Path) | $($r.Status) | $($r.Issue) | $($r.Fix) |"
    Write-Output $line
}
