# test-all.ps1 — ejecuta TODAS las pruebas con un solo comando
$ErrorActionPreference = "Stop"

Write-Host "=== 1. Backend tests ===" -ForegroundColor Cyan
dotnet test tests\Brujula.Api.Tests\Brujula.Api.Tests.csproj
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "`n=== 2. Frontend tests ===" -ForegroundColor Cyan
Push-Location src\Brujula.Web
npm test
$exitCode = $LASTEXITCODE
Pop-Location
if ($exitCode -ne 0) { exit $exitCode }

Write-Host "`n=== TODAS LAS PRUEBAS PASARON ===" -ForegroundColor Green