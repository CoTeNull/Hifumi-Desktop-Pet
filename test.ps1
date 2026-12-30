$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    & .\build.ps1
    foreach ($test in 'usage','care','upgrade','throw','shake','refresh','bot','fall','aily','input','link','life','render','motion','anchor','seam','auto','') {
        $flag = if ($test) { "--$test-test" } else { '--test' }
        & .\bin\Hifumi-3.35.exe $flag | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "$flag failed ($LASTEXITCODE)" }
        Write-Output "$flag passed"
    }
} finally { Pop-Location }
