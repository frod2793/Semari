# [기능]: Unity 연결 없이 정리 후 감사의 결과 판정 계약을 검증한다. [작성자]: 윤승종
$ErrorActionPreference = 'Stop'
$tokens = $null
$parseErrors = $null
$path = Join-Path $PSScriptRoot 'RunSemariUiAfterCleanup20261108.ps1'
$ast = [System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$tokens, [ref]$parseErrors)
if ($parseErrors.Count -ne 0) { throw '래퍼 구문 분석에 실패했습니다.' }
$function = $ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Get-SemariAuditStatus' }, $true)
if (@($function).Count -ne 1) { throw '결과 판정 함수가 없습니다.' }
Invoke-Expression $function[0].Extent.Text
function Assert-Rejected([scriptblock]$Action) {
    $rejected = $false
    try { & $Action | Out-Null } catch { $rejected = $true }
    if (-not $rejected) { throw '실패 결과를 허용했습니다.' }
}
$ids = @('P1-01','P1-02','P1-03','P1-04','P1-05','P1-06','P1-07','P2-01','P2-02','P3-01','P3-02','P3-03','P3-04','P3-05','P4-01','P4-02','P5-01','P5-02','P5-03','P5-04')
$requirements = @($ids | ForEach-Object { [pscustomobject]@{ id = $_; status = 'PASS' } })
$counts = [pscustomobject]@{ PASS = 20; PARTIAL = 0; FAIL = 0; NOT_RUN = 0 }
$audit = [pscustomobject]@{ overallSuccess = $true; executionInterrupted = $false; statusCounts = $counts; requirements = $requirements }
$flat = [pscustomobject]@{ success = $true; result = ($audit | ConvertTo-Json -Depth 8 -Compress) }
$wrapped = [pscustomobject]@{ success = $true; errors = @(); data = [pscustomobject]@{ result = $flat } }
if ((Get-SemariAuditStatus $flat) -cne 'PASS' -or (Get-SemariAuditStatus $wrapped) -cne 'PASS') { throw '정상 결과가 거절됐습니다.' }
$audit.executionInterrupted = $true
$flat.result = $audit | ConvertTo-Json -Depth 8 -Compress
Assert-Rejected { Get-SemariAuditStatus $flat }
$audit.executionInterrupted = $false
$requirements[0].status = 'PARTIAL'; $counts.PASS = 19; $counts.PARTIAL = 1; $audit.overallSuccess = $false
$flat.result = $audit | ConvertTo-Json -Depth 8 -Compress
if ((Get-SemariAuditStatus $flat) -cne 'PARTIAL_OR_NOT_RUN') { throw '부분 결과가 승격됐습니다.' }
$requirements[0].status = 'NOT_RUN'; $counts.PARTIAL = 0; $counts.NOT_RUN = 1
$flat.result = $audit | ConvertTo-Json -Depth 8 -Compress
if ((Get-SemariAuditStatus $wrapped) -cne 'PARTIAL_OR_NOT_RUN') { throw '미실행 결과가 승격됐습니다.' }
$requirements[0].status = 'FAIL'; $flat.result = $audit | ConvertTo-Json -Depth 8 -Compress
Assert-Rejected { Get-SemariAuditStatus $flat }
$requirements[0].status = 'BLOCKED'; $flat.result = $audit | ConvertTo-Json -Depth 8 -Compress
Assert-Rejected { Get-SemariAuditStatus $wrapped }
$requirements[0].status = 'PASS'; $requirements[1].id = $requirements[0].id
$flat.result = $audit | ConvertTo-Json -Depth 8 -Compress
Assert-Rejected { Get-SemariAuditStatus $flat }
$flat.result = '{bad json'
Assert-Rejected { Get-SemariAuditStatus $flat }
Assert-Rejected { Get-SemariAuditStatus ([pscustomobject]@{ success = $true; data = [pscustomobject]@{} }) }
