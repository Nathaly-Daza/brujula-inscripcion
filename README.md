# Brújula Mercadeo — Sistema de inscripción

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
| .NET SDK | 10 u 11 | `dotnet --version` |
| Docker Desktop | 28+ | `docker --version` |
| Node.js | 18+ | `node --version` |
| Git | 2.40+ | `git --version` |

> **Nota:** para compilar y ejecutar un proyecto configurado con .NET/ASP.NET Core 11, utiliza el SDK compatible con .NET 11.

## Instalación y configuración

Los siguientes comandos están escritos para **PowerShell** y deben ejecutarse desde la carpeta indicada.

### 1. Clonar el repositorio

```powershell
git clone <URL-del-repo> brujula-inscripcion
cd brujula-inscripcion
```

### 2. Configurar las variables de entorno

Crea el archivo `.env` a partir de la plantilla:

```powershell
Copy-Item .env.example .env
notepad .env
```

Edita `.env` y establece una contraseña segura para `SA_PASSWORD`. Debe tener como mínimo 8 caracteres e incluir mayúsculas, minúsculas, números y símbolos.

Ejemplo para desarrollo local:

```dotenv
SA_PASSWORD=Brujula2026!Dev
```

Este valor es únicamente ilustrativo. Utiliza una contraseña propia y no la compartas ni la subas al repositorio.

### 3. Levantar SQL Server

Desde la raíz del repositorio:

```powershell
docker compose up -d
docker compose ps
```

La primera inicialización puede tardar entre 30 y 60 segundos. Espera a que el contenedor `brujula-sqlserver` aparezca en estado `healthy`.

#### Conexión desde SQL Server Management Studio (SSMS)

| Campo | Valor |
|---|---|
| Server name | `127.0.0.1,1433` |
| Authentication | SQL Server Authentication |
| Login | `sa` |
| Password | La configurada en `.env` |
| Encryption | Optional |
| Trust server certificate | Activado |

### 4. Crear o actualizar la base de datos

Desde la raíz del repositorio:

```powershell
cd src\Brujula.Api
dotnet ef database update
```

La migración crea las tablas `Contacto` y `Autorizacion`, junto con los siguientes índices:

- `UX_Contacto_CorreoNormalizado`
- `IX_Contacto_Ciudad`
- `IX_Autorizacion_Contacto_Canal_Fecha`

### 5. Ejecutar el backend

Desde `src\Brujula.Api`:

```powershell
dotnet run --urls http://localhost:5000
```

La API quedará disponible en:

- API: `http://localhost:5000`
- Swagger: `http://localhost:5000/swagger`

### 6. Ejecutar el frontend

Abre otra terminal y ejecuta desde la raíz del repositorio:

```powershell
cd src\Brujula.Web
npm install
npm run dev
```

Abre la aplicación en:

`http://localhost:5173`

## Ejecutar las pruebas automatizadas

Para ejecutar las pruebas de backend y frontend desde la raíz del repositorio:

```powershell
dotnet test
cd src\Brujula.Web
npm test
cd ..\..
```

**Resultado esperado:**

- Backend: 8 de 8 pruebas aprobadas.
- Frontend: 3 de 3 pruebas aprobadas.

> Si deseas ejecutar todo en una sola línea de PowerShell, puedes usar:
>
> ```powershell
> dotnet test; cd src\Brujula.Web; npm test; cd ..\..
> ```

## Volumetría y objetivos de rendimiento

El sistema está diseñado considerando la siguiente volumetría de referencia:

| Métrica | Objetivo |
|---|---:|
| Contactos | 1.812.447 |
| Registros de autorización | 4.630.112 |
| Inscripciones en pico | 2.310 por minuto |
| `POST /api/contactos` | p95 ≤ 300 ms a 40 req/s |
| `GET /api/contactos` | p95 ≤ 500 ms para cualquier filtro y página |

Los cinco contactos y nueve registros de autorización de ejemplo incluidos en el enunciado se encuentran en `tests/fixtures/`:

- `contactos.csv`
- `autorizaciones.csv`

## Accesibilidad — WCAG 2.2 AA

La auditoría de accesibilidad se realiza con **axe-core 4.10.2**.

Con el frontend ejecutándose en `http://localhost:5173`, sigue estos pasos:

1. Abre la aplicación en Chrome.
2. Abre las herramientas de desarrollador con `F12`.
3. Selecciona la pestaña **Console**.
4. Si Chrome muestra una protección contra pegado en la consola, escribe `permitir pegado` y pulsa `Enter`.
5. Pega y ejecuta el siguiente código:

```javascript
const s = document.createElement('script');
s.src = 'https://cdn.jsdelivr.net/npm/axe-core@4.10.2/axe.min.js';

s.onload = async () => {
  const r = await window.axe.run();

  console.log('VIOLATIONS:', r.violations.length);
  console.log(
    JSON.stringify(
      r.violations.map(v => ({
        id: v.id,
        impact: v.impact,
        help: v.help,
        nodes: v.nodes.length
      })),
      null,
      2
    )
  );
};

document.head.appendChild(s);
```

**Resultado esperado:**

```text
VIOLATIONS: 0
[]
```

Este resultado indica que axe-core no encontró violaciones en la página auditada. La auditoría debe repetirse sobre las vistas y estados relevantes de la aplicación para ampliar la cobertura.

## Benchmark de rendimiento

El endpoint más exigente para la medición de referencia es:

`POST /api/contactos`

Objetivo: **p95 ≤ 300 ms con una carga de 40 solicitudes por segundo**.

### Medición rápida con PowerShell

Con el backend y SQL Server en ejecución, abre PowerShell y ejecuta:

```powershell
$resultados = 1..40 | ForEach-Object {
    $body = '{"nombre":"Test' + $_ +
        '","correo":"perf' + $_ +
        '@correo.com","celular":"3001234567",' +
        '"ciudad":"Bogotá","campana":"BF-2026",' +
        '"versionPolitica":"PTD-2026-03",' +
        '"canales":["correo"]}'

    $t = Measure-Command {
        Invoke-WebRequest `
            -Uri http://localhost:5000/api/contactos `
            -Method POST `
            -ContentType "application/json" `
            -Body $body `
            -UseBasicParsing | Out-Null
    }

    [PSCustomObject]@{
        N  = $_
        Ms = [math]::Round($t.TotalMilliseconds, 2)
    }
}

$resultados |
    Measure-Object -Property Ms -Average -Minimum -Maximum |
    Format-Table
```

El resultado de referencia esperado es un tiempo promedio y máximo inferior a 300 ms.

> **Importante:** esta medición es una comprobación rápida de latencia y no equivale a una prueba de carga sostenida de 40 solicitudes por segundo. Para validar formalmente el objetivo de p95, utiliza una herramienta de carga que genere concurrencia y calcule percentiles sobre una muestra representativa.

## Estructura del proyecto

```text
brujula-inscripcion/
├── src/
│   ├── Brujula.Api/          # Backend ASP.NET Core
│   └── Brujula.Web/          # Frontend React + Vite
├── tests/
│   ├── Brujula.Api.Tests/    # Pruebas xUnit contra SQL Server real
│   └── fixtures/
│       ├── contactos.csv
│       └── autorizaciones.csv
├── docker-compose.yml        # SQL Server 2022
├── .env.example              # Plantilla de variables de entorno
├── .env                      # Variables locales; no subir a Git
├── DECISIONES.md             # Decisiones técnicas
├── INCIDENTE.md              # Análisis del incidente
├── RIESGOS.md                # Matriz de riesgos
├── GUIA-EXTENSION.md         # Guía para agregar el canal SMS
└── README.md                 # Documentación principal
```

## Documentación adicional

El repositorio incluye los siguientes documentos de apoyo:

| Archivo | Descripción |
|---|---|
| `DECISIONES.md` | Registro de decisiones técnicas, alternativas consideradas y trade-offs. |
| `INCIDENTE.md` | Análisis del incidente del Black Friday. |
| `RIESGOS.md` | Matriz de riesgos técnicos y de cumplimiento. |
| `GUIA-EXTENSION.md` | Guía paso a paso para agregar el canal SMS. |

## Notas de seguridad

- El archivo `.env` está incluido en `.gitignore`. **Nunca subas credenciales al repositorio.**
- En producción, gestiona los secretos mediante `dotnet user-secrets` durante el desarrollo o un servicio especializado como Azure Key Vault.
- La autenticación del endpoint `GET /api/contactos` es simulada mediante el token fijo `demo-token-2026`. En producción debe reemplazarse por un mecanismo de autenticación y autorización real, por ejemplo JWT, con configuración segura de emisión, validación, expiración y permisos.
- Los datos personales se enmascaran en el servidor. El cliente no debe recibir el correo electrónico ni el número de celular completos.
- No utilices credenciales ni datos personales reales en pruebas o entornos de demostración.

## Consideraciones antes de desplegar en producción

Este README describe el entorno local y los objetivos de referencia del proyecto. Antes de un despliegue productivo, verifica como mínimo:

1. Que las credenciales y secretos estén almacenados en un gestor seguro.
2. Que la autenticación simulada haya sido reemplazada por autenticación real.
3. Que las políticas de autorización estén configuradas y probadas.
4. Que las migraciones de base de datos se ejecuten mediante un proceso controlado.
5. Que se hayan ejecutado pruebas de carga representativas y se hayan medido percentiles p95.
6. Que la auditoría de accesibilidad cubra las vistas y estados principales.
7. Que los registros y mensajes de error no expongan información personal ni secretos.

---

**Brújula Mercadeo S.A.S. — Sistema de inscripción**
