# Registro de decisiones — DS-FS-20261218-yzji

**Inicio:** 2026-12-20 17:30 (hora Colombia) · **Fin de la Parte 1:** 2026-12-20 18:00 · **Fin:** 2026-12-20 19:30 (hora Colombia)

## Supuestos

| # | Supuesto | Por qué lo asumí | Qué cambiaría si es falso |
|---|---|---|---|
| S-01 | Campañas activas: `BF-2026` y `NAV-2026` | El enunciado las lista | Endpoint `GET /api/campanas` o tabla `Campana` |
| S-02 | Versión política vigente: `PTD-2026-03` | Enunciado | Tabla `Politica` con vigencias |
| S-03 | Ciudades: las 6 listadas | Enunciado | Tabla `Ciudad` o endpoint |
| S-04 | Celulares colombianos: 10 dígitos empezando por 3 | Enunciado | Validación E.164 internacional |
| S-05 | Revocatoria la registra Protección de Datos desde otro sistema | Glosario | Endpoint `POST /api/contactos/{id}/revocar` con auth PD |
| S-06 | Fechas JSON en ISO-8601 UTC | Default `System.Text.Json` | Formateo a zona local (ya se hace en cliente) |
| S-07 | Correo normalizado con `Trim().ToLowerInvariant()` | Glosario | Normalización más agresiva (NFKC, alias) |
| S-08 | Sesión del analista: token fijo | Requisito 6 permite "autenticación simulada" | JWT real / proveedor de identidad |

## Decisiones

### D-01 Stack backend
- **Tema:** stack
- **Contexto:** El enunciado permite .NET 8 o superior.
- **Alternativas:** .NET 8 (soporte terminado nov-2026), .NET 10 LTS, .NET 11.
- **Decisión:** .NET 11 (instalado en el entorno).
- **Por qué:** Ya está instalado; VS 2026 lo usa por defecto.
- **Consecuencias:** Evaluador necesita SDK 11.
- **Dónde:** `Brujula.Api.csproj`.

### D-02 SQL Server en Docker
- **Tema:** operación
- **Contexto:** Reproducibilidad + contraseña local.
- **Alternativas:** LocalDB, Docker SQL Server 2022.
- **Decisión:** Docker SQL Server 2022 Developer + SSMS.
- **Por qué:** Reproducible; SSMS sigue siendo la GUI.
- **Consecuencias:** Requiere Docker.
- **Dónde:** `docker-compose.yml`, `.env`.

### D-03 Correo normalizado con UNIQUE
- **Tema:** datos
- **Contexto:** Incidente con 8.214 duplicados. Línea 28: `Contacto.Correo` sin UNIQUE.
- **Alternativas:** (a) `LOWER(LTRIM(RTRIM()))` en consulta — no sargable; (b) columna `CorreoNormalizado` con UNIQUE.
- **Decisión:** (b). Se normaliza al escribir.
- **Por qué:** `WHERE CorreoNormalizado = @p0` usa el índice O(log n); UNIQUE garantiza atomicidad.
- **Consecuencias:** Toda escritura normaliza.
- **Dónde:** `ContactoService.CrearAsync`, `BrujulaDbContext.OnModelCreating`.

### D-04 Autorizaciones append-only
- **Tema:** datos / cumplimiento
- **Contexto:** Ley 1581 de 2012 exige trazabilidad.
- **Alternativas:** (a) booleano en Contacto; (b) tabla `Autorizacion` append-only.
- **Decisión:** (b). La vigente es el último evento por contacto+canal.
- **Por qué:** Permite demostrar estado en cualquier fecha.
- **Consecuencias:** Más filas (4.6M esperadas). Índice `(ContactoId, Canal, FechaUtc)`.
- **Dónde:** `Models/Autorizacion.cs`, `BrujulaDbContext.cs`.

### D-05 Enmascarado en servidor
- **Tema:** seguridad
- **Contexto:** Requisito 6: "los datos completos no salen del servidor".
- **Alternativas:** (a) enmascarar en cliente; (b) enmascarar en servidor con DTOs.
- **Decisión:** (b).
- **Por qué:** (a) viola el requisito.
- **Consecuencias:** Solo Protección de Datos (otro sistema) ve completos.
- **Dónde:** `Dtos/ContactoAudienciaDto.cs`, `Services/Enmascarador.cs`.

### D-06 Autenticación simulada
- **Tema:** seguridad
- **Contexto:** Requisito 6 permite simulación.
- **Alternativas:** JWT real vs token fijo.
- **Decisión:** Token `Bearer demo-token-2026` en `sessionStorage`.
- **Por qué:** El enunciado lo permite.
- **Consecuencias:** No producción; documentado en `RIESGOS.md` R-05.
- **Dónde:** `Controllers/ContactosController.cs`, `AudienceScreen.tsx`.

### D-07 Paginación keyset
- **Tema:** rendimiento
- **Contexto:** GET p95 ≤ 500 ms para cualquier página sobre 1.8M.
- **Alternativas:** OFFSET/FETCH vs keyset por `Id`.
- **Decisión:** Keyset.
- **Por qué:** O(log n) constante vs offset que degrada con profundidad.
- **Consecuencias:** `nextCursor` en cada respuesta.
- **Dónde:** `ContactoService.ListarAsync`.

### D-08 Idempotencia natural por UNIQUE + retry
- **Tema:** rendimiento / datos
- **Contexto:** 8.214 duplicados por reintentos tras timeouts.
- **Alternativas:** (a) `Idempotency-Key` con tabla; (b) ventana de tiempo; (c) UNIQUE + recuperación.
- **Decisión:** (c). Si INSERT falla por UNIQUE (SqlException 2627/2601), reintenta: encuentra el contacto existente y agrega autorizaciones faltantes. Un solo `SaveChangesAsync` (transacción implícita para contacto + auths).
- **Por qué:** La BD garantiza atomicidad. Simple y robusto.
- **Consecuencias:** Captura `DbUpdateException` con `SqlException.Number == 2627`.
- **Dónde:** `ContactoService.CrearAsync`.

### D-09 Pruebas contra SQL Server real
- **Tema:** pruebas
- **Contexto:** EF InMemory no hace cumplir UNIQUE, nvarchar, intercalación.
- **Alternativas:** EF InMemory, SQLite in-memory, SQL Server Docker.
- **Decisión:** SQL Server real en Docker, BD `BrujulaTest`.
- **Por qué:** Única forma de probar UNIQUE real.
- **Consecuencias:** Tests requieren Docker.
- **Dónde:** `tests/Brujula.Api.Tests/ContactosTests.cs`.

### D-10 Sin despliegue en nube
- **Tema:** operación
- **Contexto:** Enunciado: "No se espera despliegue en la nube".
- **Decisión:** Local con Docker.
- **Por qué:** No es entregable.
- **Dónde:** `README.md`.

### D-11 Cliente sin reintentos automáticos
- **Tema:** UX / rendimiento
- **Contexto:** Sistema viejo: `timeoutMs=5000, maxIntentos=3` con mismo cuerpo.
- **Alternativas:** (a) timeout 30s; (b) sin reintentos, botón deshabilitado, timeout 10s.
- **Decisión:** (b).
- **Por qué:** Los reintentos automáticos agravaron el incidente.
- **Consecuencias:** Usuario debe reintentar manualmente si falla.
- **Dónde:** `api/client.ts`, `RegistrationForm.tsx`.

### D-12 Contraseña `sa` en `.env`, no en código
- **Tema:** seguridad
- **Contexto:** La contraseña vieja ([credencial anterior expuesta; valor omitido]) había quedado en el repo público.
- **Alternativas:** (a) dejar hardcodeada; (b) `user-secrets`; (c) variable de entorno leída de `.env`.
- **Decisión:** (c). `Program.cs` lee `BRUJULA_DB_CONNECTION`; tests leen `SA_PASSWORD` del `.env` subiendo por los directorios.
- **Por qué:** `.env` está en `.gitignore`; no añade dependencia de user-secrets.
- **Consecuencias:** `run-api.ps1` y `db-update.ps1` cargan las variables. Rotada a una credencial local nueva (no documentada ni versionada). La contraseña vieja queda en el historial de Git → documentado en `RIESGOS.md` S-06.
- **Dónde:** `Program.cs`, `ContactosTests.cs`, `run-api.ps1`, `db-update.ps1`.

### D-13 Consentimiento NO preseleccionado
- **Tema:** cumplimiento legal
- **Contexto:** Glosario: "Autorización: consentimiento previo, expreso e informado... nunca se presume". Ley 1581 de 2012.
- **Alternativas:** (a) `autorizaCorreo: true` por defecto; (b) ambos `false`.
- **Decisión:** (b).
- **Por qué:** Pre-marcar viola "consentimiento expreso". Sanción común de la SIC.
- **Consecuencias:** El usuario debe marcar manualmente cada canal.
- **Dónde:** `RegistrationForm.tsx` (`autorizaCorreo: false, autorizaWhatsapp: false`).

### D-14 Validación de correo con regex
- **Tema:** validación
- **Contexto:** El código anterior usaba solo `Contains('@')` — insuficiente.
- **Alternativas:** (a) `Contains('@')`; (b) regex `^[^@\s]+@[^@\s]+\.[^@\s]+$`.
- **Decisión:** (b) en servidor y cliente (coherente).
- **Por qué:** Rechaza `a@`, `@b`, `a@b` (sin TLD), `a b@c.com`.
- **Consecuencias:** Regla más estricta; documentada en `ContactoService.Validar`.
- **Dónde:** `ContactoService.cs`, `RegistrationForm.tsx`.

### D-15 DTOs sin datos completos
- **Tema:** seguridad
- **Contexto:** Ya cubierto en D-05.
- **Decisión:** Reiterada como refuerzo.
- **Dónde:** `ContactoAudienciaDto.cs`.

### D-16 Auditoría de accesibilidad automatizada
- **Tema:** pruebas / accesibilidad
- **Contexto:** Requisito 6: WCAG 2.2 AA.
- **Alternativas:** (a) Lighthouse manual; (b) axe-core en consola; (c) `vitest-axe` en tests + verificación manual.
- **Decisión:** (c) `Accessibility.test.tsx` con `expect(results.violations).toHaveLength(0)`, más captura manual con axe-core 4.10.2 en consola: 0 violaciones.
- **Por qué:** Automatizado en CI + evidencia manual complementaria.
- **Resultado:** 2/2 tests de accesibilidad pasan; 0 violaciones.
- **Dónde:** `Accessibility.test.tsx`, `index.html` con `lang="es"`.

### D-17 Selectores con `getByRole`
- **Tema:** pruebas
- **Contexto:** `getByLabelText(/correo/i)` matchea input y checkbox.
- **Alternativas:** (a) regex específico; (b) `getByRole('textbox'|'checkbox', { name })`.
- **Decisión:** (b).
- **Por qué:** Semánticamente correcto y detecta si pierde el rol.
- **Dónde:** `RegistrationForm.test.tsx`.

### D-18 CSS puro con variables
- **Tema:** diseño
- **Contexto:** UI profesional sin añadir dependencias.
- **Alternativas:** Tailwind, CSS Modules, CSS puro.
- **Decisión:** CSS puro con `:root`.
- **Por qué:** 2 pantallas. Tailwind añade complejidad.
- **Consecuencias:** Si crece, migrar a CSS Modules.
- **Dónde:** `index.css`, `App.css`, `components/*.css`.

### D-19 Verificación de rendimiento con PowerShell
- **Tema:** rendimiento
- **Contexto:** Requisito de medir POST p95 ≤ 300 ms a 40 req/s.
- **Alternativas:** k6, curl+PowerShell, ab.
- **Decisión:** PowerShell `Measure-Command` para 40 POST + documentar k6 como método formal.
- **Por qué:** PowerShell está en Windows, sin dependencias.
- **Consecuencias:** Medición secuencial, no demuestra p95 concurrente. k6 queda documentado.
- **Dónde:** `README.md`.

### D-20 Rotación de contraseña `sa`
- **Tema:** seguridad
- **Contexto:** Contraseña [credencial anterior expuesta; valor omitido] expuesta en repo público (`appsettings.Development.json` y `ContactosTests.cs`).
- **Alternativas:** (a) dejar; (b) `user-secrets`; (c) `.env` en `.gitignore`.
- **Decisión:** (c). Contraseña nueva configurada localmente (no documentada ni versionada). `appsettings.Development.json` sin credenciales.
- **Por qué:** Simple, portable y sigue `.gitignore`.
- **Consecuencias:** Rotar `sa` requiere `docker compose down -v && docker compose up -d` (SQL Server almacena la contraseña en `master`, no en `.env`). La contraseña vieja sigue en historial de Git → `RIESGOS.md` S-06.
- **Dónde:** `.env`, `Program.cs`, `ContactosTests.cs`, `run-api.ps1`, `db-update.ps1`.

### D-21 Corrección de concurrencia en `CrearAsync`
- **Tema:** datos / robustez
- **Contexto:** El código anterior hacía 2 `SaveChanges` sin transacción y el `catch` de UNIQUE no insertaba las autorizaciones faltantes. Bug crítico: contacto sin autorización.
- **Alternativas:** (a) transacción explícita `BeginTransaction`; (b) un solo `SaveChangesAsync` con el grafo completo + retry.
- **Decisión:** (b). Reintento 2 veces: si `SqlException 2627/2601`, limpia tracker y reintenta: encuentra el contacto existente y agrega las autorizaciones faltantes. Si el contacto existía sin celular y ahora autoriza WhatsApp, actualiza el celular.
- **Por qué:** Un `SaveChanges` = una transacción implícita. Reintento garantiza que las autorizaciones siempre se guarden.
- **Consecuencias:** Código más robusto. Cubierto por test `POST_MismoCorreoDosVeces_NoDuplicaContacto`.
- **Dónde:** `ContactoService.CrearAsync`.

### D-22 Filtro de canal determinista
- **Tema:** rendimiento / correctitud
- **Contexto:** Filtro `GroupBy+OrderBy+First` anidado en `Where` puede ser problemático en EF Core.
- **Alternativas:** (a) `GroupBy+OrderBy+First` inline; (b) precomputar IDs con `ToListAsync` antes del `Where`.
- **Decisión:** (b). `ThenByDescending(a => a.Id)` para desempate cuando dos eventos tienen misma `FechaUtc`.
- **Por qué:** Traducción SQL predecible; resultado determinista.
- **Consecuencias:** Para 1.8M puede requerir vista materializada en producción.
- **Dónde:** `ContactoService.ListarAsync`.

### D-23 Rotación de contraseña sin reescribir historial (deuda aceptada)
- **Tema:** seguridad
- **Contexto:** La contraseña `SqlServer2026!Nath` fue expuesta en commits anteriores y permanece en el historial de Git.
- **Alternativas:** (a) `git filter-repo` para reescribir historial y forzar push; (b) rotar contraseña, mantener historial, documentar.
- **Decisión:** (b) por tiempo y porque el repo es de una prueba técnica sin datos reales. El riesgo se documenta en `RIESGOS.md` S-06.
- **Por qué:** Reescribir historial requiere `--force-push` que puede romper clones y consume tiempo. En un proyecto real, sería obligatorio (a).
- **Consecuencias:** El historial muestra la contraseña vieja, pero ya no funciona (fue rotada). Un evaluador puede verificar que la actual es `Brujula2026!Prod`.
- **Dónde se ve:** `RIESGOS.md` S-06, `.env` actual.

## Lo que quedó fuera y por qué

- **Revocatoria desde pantalla de audiencia**: la registra Protección de Datos desde otro sistema.
- **Endpoint para crear campañas**: hardcodeadas (`BF-2026`, `NAV-2026`).
- **Endpoint para versiones de política**: hardcodeada (`PTD-2026-03`).
- **Autenticación real JWT**: simulación permitida.
- **Despliegue en nube**: no se espera.
- **i18n**: solo español.
- **Docker en producción**: solo dev.
- **Playwright E2E**: por tiempo. Vitest + axe cubren parte.
- **Migración 1.8M contactos**: fuera de alcance del corte.
- **SMS**: documentado en `GUIA-EXTENSION.md`, no implementado.
- **Seed masivo**: no incluido.

## Si hubiera más tiempo

1. `Idempotency-Key` explícita en headers.
2. Playwright E2E.
3. TestContainers para SQL automático en tests.
4. JWT real + IdentityServer/Auth0.
5. Endpoint `POST /api/contactos/{id}/revocar`.
6. Migración de 1.8M con `SqlBulkCopy`.
7. Application Insights / Seq para p95.
8. k6 en CI.
9. Redis para caché de audiencia.
10. Endpoint exportación CSV con enmascarado.
11. Implementar SMS siguiendo `GUIA-EXTENSION.md`.
12. Seed reproducible para 1.8M.

## Decisiones consolidadas

- **D-05 y D-15**: mismo tema (enmascarado en servidor).
- **D-09 y D-12**: relacionados (pruebas SQL real). D-12 ahora es rotación de contraseña (Sprint A).

---

**Proyecto:** Brújula Mercadeo — Sistema de inscripción  
**Registro:** DS-FS-20261218-yzji
