# Brújula Mercadeo — Sistema de inscripción
Nathaly Daza
Corte vertical del nuevo sistema de inscripción para **Brújula Mercadeo S.A.S.**

Este repositorio contiene una solución de inscripción compuesta por una API REST, una aplicación web y una base de datos SQL Server. Incluye pruebas automatizadas, criterios de accesibilidad y documentación técnica complementaria.

## Stack tecnológico

| Componente | Tecnología |
|---|---|
| Backend | ASP.NET Core 11 (C#) |
| ORM | Entity Framework Core 11 |
| Base de datos | SQL Server 2022 Developer en Docker |
| Frontend | React 19 + TypeScript + Vite |
| Pruebas backend | xUnit + SQL Server real (Docker) |
| Pruebas frontend | Vitest + React Testing Library |
| Accesibilidad | axe-core — WCAG 2.2 AA |

## Requisitos previos

| Herramienta | Versión mínima | Comando de verificación |
|---|---:|---|
| .NET SDK | 11 | `dotnet --version` |
| Docker Desktop | 28+ | `docker --version` |
| Node.js | 22.12+ (Vite 8 lo exige) | `node --version` |
| Git | 2.40+ | `git --version` |

## Instalación y configuración

Todos los comandos son para **PowerShell** desde la raíz del repo.

### 1. Clonar el repositorio

```powershell
git clone <URL-del-repo> brujula-inscripcion
cd brujula-inscripcion
```

### 2. Configurar variables de entorno

```powershell
Copy-Item .env.example .env
notepad .env
```

Edita `.env` y establece una contraseña segura para `SA_PASSWORD` (mínimo 8 caracteres, mayúscula, minúscula, número y símbolo). Ejemplo:

```dotenv
SA_PASSWORD=CAMBIA_ESTE_VALOR_POR_UNA_CLAVE_LOCAL_SEGURA
SQL_PORT=1433
```

### 3. Levantar SQL Server

```powershell
docker compose up -d
docker compose ps
```

Espera a que `brujula-sqlserver` esté en estado `healthy` (~30-60 s).

**Conexión desde SSMS:**

| Campo | Valor |
|---|---|
| Server name | `127.0.0.1,1433` |
| Authentication | SQL Server Authentication |
| Login | `sa` |
| Password | La del `.env` |
| Encryption | Optional |
| Trust server certificate | ✅ Activado |

### 4. Crear la base de datos y aplicar migraciones

**Importante**: la cadena de conexión viene de una variable de entorno que se define en `.env`. Los scripts de abajo la cargan automáticamente.

Primero, crea la base de datos:

```powershell
$envFile = Get-Content ".env" | ConvertFrom-StringData
docker exec -it brujula-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envFile.SA_PASSWORD -C -Q "CREATE DATABASE BrujulaDb"
```

Luego aplica las migraciones:

```powershell
.\db-update.ps1
```

La migración crea las tablas `Contacto` y `Autorizacion` con los índices:
- `UX_Contacto_CorreoNormalizado` (UNIQUE)
- `IX_Contacto_Ciudad`
- `IX_Autorizacion_Contacto_Canal_Fecha`

### 5. Ejecutar el backend

```powershell
.\run-api.ps1
```

La API queda en:
- API: `http://localhost:5000`
- Swagger: `http://localhost:5000/swagger`

**Nota**: `run-api.ps1` carga `BRUJULA_DB_CONNECTION` desde `.env` antes de ejecutar `dotnet run`.

### 6. Ejecutar el frontend

En otra terminal:

```powershell
cd src\Brujula.Web
npm install
npm run dev
```

Abre `http://localhost:5173`.

## Ejecutar TODAS las pruebas con un solo comando

```powershell
.\test-all.ps1
```

Cubre:

| Suite | Cantidad | Framework |
|---|---:|---|
| Backend | **11** | xUnit + SQL Server real (Docker) |
| Frontend | **6** | Vitest + Testing Library + axe-core |
| **Total** | **17** | |

Resultado esperado: `Passed: 11` (backend) + `6 passed` (frontend) + `TODAS LAS PRUEBAS PASARON`.

## Volumetría y objetivos de rendimiento

El sistema está diseñado para:

| Métrica | Objetivo |
|---|---:|
| Contactos | 1.812.447 |
| Registros de autorización | 4.630.112 |
| Inscripciones en pico | 2.310/min |
| `POST /api/contactos` | p95 ≤ 300 ms a 40 req/s |
| `GET /api/contactos` | p95 ≤ 500 ms para cualquier filtro y página |

### Cómo cargar datos de ejemplo

```powershell
$envFile = Get-Content ".env" | ConvertFrom-StringData
Get-Content db\seed.sql -Raw | docker exec -i brujula-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envFile.SA_PASSWORD -C -d BrujulaDb

## Accesibilidad WCAG 2.2 AA

**Auditoría automatizada** (incluida en `npm test`):

```powershell
cd src\Brujula.Web
npm test
```

Los tests de `Accessibility.test.tsx` ejecutan `axe-core` sobre los componentes `RegistrationForm` y `AudienceScreen` y verifican `expect(results.violations).toHaveLength(0)`. **Pasan 2/2.**

**Auditoría manual en navegador** (evidencia complementaria):

Con el frontend en `http://localhost:5173`, abre DevTools (F12) → Console → si Chrome pide `permitir pegado`, escríbelo y pulsa Enter → pega:

```javascript
const s = document.createElement('script');
s.src = 'https://cdn.jsdelivr.net/npm/axe-core@4.10.2/axe.min.js';
s.onload = async () => {
  const r = await window.axe.run();
  console.log('VIOLATIONS:', r.violations.length);
  console.log(JSON.stringify(r.violations.map(v => ({
    id: v.id, impact: v.impact, help: v.help, nodes: v.nodes.length
  })), null, 2));
};
document.head.appendChild(s);
```

Resultado: `VIOLATIONS: 0` y `[]`.

## Benchmark de rendimiento

El endpoint más exigente es `POST /api/contactos` (p95 ≤ 300 ms a 40 req/s).

### Medición rápida con PowerShell (40 POST secuenciales)

```powershell
$resultados = 1..40 | ForEach-Object {
    $body = '{"nombre":"Perf' + $_ +
        '","correo":"perf' + $_ +
        '@correo.com","celular":"3001234567",' +
        '"ciudad":"Bogotá","campana":"BF-2026",' +
        '"versionPolitica":"PTD-2026-03",' +
        '"canales":["correo"]}'
    $t = Measure-Command {
        Invoke-WebRequest -Uri http://localhost:5000/api/contactos `
            -Method POST -ContentType "application/json" `
            -Body $body -UseBasicParsing | Out-Null
    }
    [PSCustomObject]@{ N = $_; Ms = [math]::Round($t.TotalMilliseconds, 2) }
}
$resultados | Measure-Object -Property Ms -Average -Minimum -Maximum | Format-Table
```

**Importante**: esta medición es secuencial, no concurrente. Sirve como comprobación de latencia, **no** valida el p95 a 40 req/s. Para eso se requiere `k6` o similar (ver `DECISIONES.md` D-19).

### Validación formal con k6 (recomendado)

```powershell
# Instalar k6: https://k6.io/docs/get-started/installation/
k6 run perf/post-contactos.js
```

## Estructura del proyecto

```text
brujula-inscripcion/
├── src/
│   ├── Brujula.Api/          # Backend ASP.NET Core
│   └── Brujula.Web/          # Frontend React + Vite
├── tests/
│   └── Brujula.Api.Tests/    # 11 pruebas xUnit contra SQL Server real
├── docker-compose.yml        # SQL Server 2022 con healthcheck
├── .env.example              # Plantilla de variables
├── .env                      # NO se sube a Git
├── run-api.ps1               # Arranca la API con la cadena de conexión del .env
├── db-update.ps1             # Aplica migraciones EF Core
├── test-all.ps1              # Ejecuta TODAS las pruebas (backend + frontend)
├── DECISIONES.md
├── INCIDENTE.md
├── RIESGOS.md
├── GUIA-EXTENSION.md
└── README.md
```

## Documentación adicional

| Archivo | Descripción |
|---|---|
| `DECISIONES.md` | 22 decisiones técnicas con alternativas y trade-offs |
| `INCIDENTE.md` | Análisis del incidente del Black Friday 27/11/2026 |
| `RIESGOS.md` | Matriz de 15 riesgos técnicos + 6 de seguridad + 3 de negocio |
| `GUIA-EXTENSION.md` | Guía paso a paso para agregar el canal SMS |

## Notas de seguridad

- `.env` está en `.gitignore` — nunca se sube al repo.
- La contraseña `sa` se rota editando `.env` + `docker compose down -v && docker compose up -d`. **Cambiar `.env` solo no cambia la contraseña de un SQL Server ya inicializado**; hay que recrear el volumen o ejecutar `ALTER LOGIN sa WITH PASSWORD = '...'` desde SSMS.
- `demo-token-2026` es una autenticación simulada. **No se imprime en la UI**. En producción debe reemplazarse por JWT real.
- Los datos personales se enmascaran en el servidor. El cliente nunca ve correo ni celular completos.
- En producción, los secretos van en un gestor (Azure Key Vault, AWS Secrets Manager).

## Consideraciones antes de producción

1. Autenticación real (JWT + proveedor de identidad).
2. Secretos en gestor (no `.env`).
3. Migraciones en proceso controlado (no `dotnet ef database update` manual).
4. Pruebas de carga k6 sobre volumen real (1.8M).
5. Auditoría de accesibilidad ampliada (Playwright + axe en CI).
6. Sanitización de logs (no datos personales).
7. Monitoreo p95 con alertas.
8. Backups automáticos de SQL Server.

---

**Brújula Mercadeo S.A.S. — Sistema de inscripción**  
**Registro:** DS-FS-20261218-yzji
