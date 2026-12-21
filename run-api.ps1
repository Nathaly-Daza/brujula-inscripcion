# run-api.ps1 — arranca la API con la cadena de conexión del .env
$envFile = Get-Content "$PSScriptRoot\.env" | ConvertFrom-StringData
$env:BRUJULA_DB_CONNECTION = "Server=127.0.0.1,1433;Database=BrujulaDb;User Id=sa;Password=$($envFile.SA_PASSWORD);TrustServerCertificate=True;Encrypt=False;"
Set-Location "$PSScriptRoot\src\Brujula.Api"
dotnet run --urls http://localhost:5000