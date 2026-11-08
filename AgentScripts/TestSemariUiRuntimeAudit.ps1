# [기능]: 외부 Unity 연결 없이 실행 래퍼의 러너 결과 판정 계약을 검증한다.
# [작성자]: 윤승종
$ErrorActionPreference = 'Stop'
$wrapperPath = Join-Path $PSScriptRoot 'RunSemariUiRuntimeAudit.ps1'
$tokens = $null
$parseErrors = $null
$ast = [System.Management.Automation.Language.Parser]::ParseFile($wrapperPath, [ref]$tokens, [ref]$parseErrors)
if ($parseErrors.Count -ne 0) { throw '래퍼 구문 분석에 실패했습니다.' }
$function = $ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Get-SemariAuditStatus' }, $true)
if (@($function).Count -ne 1) { throw '결과 판정 함수를 찾지 못했습니다.' }
Invoke-Expression $function[0].Extent.Text

function Assert-Equal($Expected, $Actual) {
    if ($Expected -cne $Actual) { throw "예상 결과가 다릅니다: $Expected / $Actual" }
}
function Assert-Rejected([scriptblock]$Action) {
    $rejected = $false
    try { & $Action | Out-Null } catch { $rejected = $true }
    if (-not $rejected) { throw '거절해야 할 결과를 허용했습니다.' }
}
$ids = @('P1-01','P1-02','P1-03','P1-04','P1-05','P1-06','P1-07','P2-01','P2-02','P3-01','P3-02','P3-03','P3-04','P3-05','P4-01','P4-02','P5-01','P5-02','P5-03','P5-04')
$requirements = @($ids | ForEach-Object { [pscustomobject]@{ id = $_; status = 'PASS' } })
$audit = [pscustomobject]@{ success = $true; errorMessage = ''; requirements = $requirements }
$flat = [pscustomobject]@{ success = $true; result = ($audit | ConvertTo-Json -Depth 8 -Compress) }
$wrapped = [pscustomobject]@{ success = $true; errors = @(); data = [pscustomobject]@{ result = $flat } }
Assert-Equal 'PASS' (Get-SemariAuditStatus $flat)
Assert-Equal 'PASS' (Get-SemariAuditStatus $wrapped)
$failedExecution = [pscustomobject]@{ success = $false; result = $flat.result }
Assert-Rejected { Get-SemariAuditStatus $failedExecution }
Assert-Rejected { Get-SemariAuditStatus ([pscustomobject]@{ success = $true; errors = @(); data = [pscustomobject]@{ result = $failedExecution } }) }

$requirements[0].status = 'PARTIAL'
$audit.success = $false
$flat.result = $audit | ConvertTo-Json -Depth 8 -Compress
Assert-Equal 'PARTIAL_OR_NOT_RUN' (Get-SemariAuditStatus $flat)
$requirements[0].status = 'NOT_RUN'
$flat.result = $audit | ConvertTo-Json -Depth 8 -Compress
Assert-Equal 'PARTIAL_OR_NOT_RUN' (Get-SemariAuditStatus $wrapped)
$requirements[0].status = 'FAIL'
$flat.result = $audit | ConvertTo-Json -Depth 8 -Compress
Assert-Rejected { Get-SemariAuditStatus $flat }
$requirements[0].status = 'BLOCKED'
$flat.result = $audit | ConvertTo-Json -Depth 8 -Compress
Assert-Rejected { Get-SemariAuditStatus $wrapped }
$requirements[0].status = 'PASS'
$audit.errorMessage = 'runner error'
$flat.result = $audit | ConvertTo-Json -Depth 8 -Compress
Assert-Rejected { Get-SemariAuditStatus $flat }
$flat.result = '{bad json'
Assert-Rejected { Get-SemariAuditStatus $flat }
Assert-Rejected { Get-SemariAuditStatus ([pscustomobject]@{ success = $true; data = [pscustomobject]@{} }) }
Write-Host '러너 결과 판정 fixture 통과'
