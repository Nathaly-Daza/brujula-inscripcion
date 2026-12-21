# Análisis del incidente — Black Friday 27/11/2026

## 1. Resumen ejecutivo

El 27 de noviembre de 2026, entre las 19:00 y las 21:40 (hora Colombia), el sistema de inscripción de **Brújula Mercadeo** falló bajo la carga del Black Friday. Se generaron **8.214 contactos duplicados** con el mismo correo.

**No fue causado por doble clic** (línea 29 del log, hipótesis del equipo web). Fue una combinación de:

1. **Consulta SQL no sargable** sobre 1.812.447 filas.
2. **Ausencia de restricción UNIQUE** sobre `Contacto.Correo`.
3. **Reintentos automáticos del cliente sin idempotencia**.

## 2. Línea de tiempo

| Hora (UTC-5) | Evento | Evidencia |
|---|---|---|
| 27/11 19:00 | Publicación de la influenciadora. Tráfico sube de 44 a 2.310/min | Líneas 03, 10 |
| 27/11 19:02:11 | Primer POST. Búsqueda tarda 212 ms | Línea 06 |
| 27/11 19:06 | CPU SQL al 97%, pool 100/100 | Línea 10 |
| 27/11 19:06:12 | Segunda consulta: 6.840 ms sobre 1.812.447 filas | Línea 13 |
| 27/11 19:06:17 | Cliente timeout 5 s → reintento con mismo cuerpo | Línea 14 |
| 27/11 19:06:18 | Primer INSERT se ejecuta (201) | Línea 17 |
| 27/11 19:06:23 | Reintento también hace scan + INSERT | Línea 21 |
| 27/11 19:06:27 | Tercer intento falla 500 por timeout de pool | Línea 22 |
| 27/11 19:20 | 18% errores 5xx, p95 7.120 ms | Línea 24 |
| 27/11 21:40 | Soporte: persona recibió 3 correos de bienvenida | Línea 25 |
| 28/11 08:10 | 8.214 correos con más de un Contacto (19:00-19:45) | Línea 26 |

## 3. Causa raíz

### 3.1 Consulta no sargable

Línea 13:

```sql
SELECT TOP 1 Id FROM Contacto WHERE LOWER(LTRIM(RTRIM(Correo))) = @p0
```

Línea 27 (DBA):

```text
índice IX_Contacto_Correo (Correo) presente; plan: Clustered Index Scan, filas leídas=1.812.447
```

**Problema**: aunque el índice existe, la consulta envuelve la columna en `LOWER(LTRIM(RTRIM(...)))`. SQL Server no puede usar el índice B-tree → hace `Clustered Index Scan` de 1.812.447 filas. Cada búsqueda ~41.233 lecturas lógicas.

**Agravante**: intercalación `Modern_Spanish_CI_AS` (línea 28). `CI` = Case Insensitive. `LOWER(...)` es redundante; no cambia el resultado, pero impide el uso del índice.

### 3.2 Ausencia de UNIQUE en `Contacto.Correo`

Línea 28:

```text
Contacto.Correo sin restricción UNIQUE
```

**Problema**: patrón "buscar-y-luego-insertar" no es atómico. Bajo concurrencia, dos peticiones pasan el SELECT sin encontrar nada y ambas insertan. Con 2.310/min, la colisión es frecuente.

### 3.3 Reintentos sin idempotencia

Líneas 04, 14, 19:

```text
cliente: enviar inscripcion intento=1 timeoutMs=5000 maxIntentos=3
19:06:17.031 timeout 5000ms intento=1; reintento intento=2 (mismo cuerpo)
19:06:22.031 timeout 5000ms intento=2; reintento intento=3
```

**Problema**: el cliente reenvía con el mismo cuerpo y sin idempotency key. El servidor procesa cada uno como nuevo. Los INSERT de líneas 17 y 21 confirman 2 filas para el mismo correo.

### 3.4 Pruebas con volumetría irreal

Línea 30:

```text
prueba de carga previa en preproducción (12.000 contactos): 2.300 inscripciones/min, POST p95=180ms, sin duplicados
```

**Por qué no detectó**: la prueba usó 12.000 contactos, no 1.8 millones. Un scan de 12K tarda ~2 ms; uno de 1.8M tarda 6+ s bajo carga.

## 4. Hipótesis descartadas

| Hipótesis | Veredicto | Evidencia |
|---|---|---|
| **Doble clic en el botón** (línea 29) | ❌ Descartada | Los reintentos son automáticos (timeout 5000ms, maxIntentos=3). Diferencia entre inserciones duplicadas: ~6 s, no milisegundos. |
| **Subir timeout a 30 s** (línea 29) | ❌ Descartada | Aumentaría el tiempo de cada petición en el servidor. Con pool saturado, agravaría el problema. |
| **Índice no existe** | ❌ Descartada | Línea 27 confirma que `IX_Contacto_Correo` existe. El problema es que la consulta no lo usa. |
| **Intercalación case-sensitive** | ❌ Descartada | `Modern_Spanish_CI_AS` ya ignora mayúsculas. `LOWER(...)` es redundante. |
| **Falta de hardware** | ❌ Descartada | El cuello de botella es la consulta no sargable (41.233 lecturas lógicas por request), no el hardware. |

## 5. Cómo el nuevo sistema lo evita

| Causa raíz | Mitigación | Dónde |
|---|---|---|
| Consulta no sargable con `LOWER(LTRIM(RTRIM()))` | Columna `CorreoNormalizado` con índice UNIQUE. `WHERE CorreoNormalizado = @p0` → Index Seek | `ContactoService.CrearAsync`, `BrujulaDbContext.OnModelCreating` |
| Sin UNIQUE | Índice `UX_Contacto_CorreoNormalizado` con `IsUnique()` | Migración `_InitialCreate` |
| Reintentos sin idempotencia | Reintento: si INSERT falla por UNIQUE (SqlException 2627/2601), recarga el contacto y agrega autorizaciones faltantes. Un solo `SaveChangesAsync` (transacción implícita) | `ContactoService.CrearAsync` |
| Cliente con reintentos 5s | Timeout 10s, sin reintentos automáticos. Botón deshabilitado tras enviar. | `api/client.ts`, `RegistrationForm.tsx` |
| Pruebas con datos irreales | Tests contra SQL Server real en Docker; volumetría documentada en README | `tests/Brujula.Api.Tests/ContactosTests.cs` |
| Dependencia de intercalación | Correo normalizado explícitamente | `ContactoService` |

## 6. Pruebas que validan las mitigaciones

`tests/Brujula.Api.Tests/ContactosTests.cs` incluye 11 pruebas. Las directamente relacionadas con el incidente:

- `POST_MismoCorreoDosVeces_NoDuplicaContacto` — idempotencia natural.
- `POST_CorreoConMayusculasYEspacios_ReutilizaContacto` — normalización.
- `GET_EnmascaraCorreoYCelular` — protección de datos.
- `POST_ValidacionFallida_DevuelveProblemDetails` — validación + problem+json.

## 7. Mejoras futuras

- **k6** con 1.8M de filas para verificar p95 ≤ 300 ms a 40 req/s.
- **Idempotency-Key** explícita en header + tabla `IdempotencyKey`.
- **Cache** de "autorización vigente" (materializado o índice cubriente).
- **Monitoreo** con `sys.dm_db_missing_index_details`.
- **Alertas**: p95 POST > 300 ms.

## 8. Conclusiones

1. **Los índices deben poder usarse**: no basta con crearlos, la consulta debe ser sargable.
2. **La integridad debe garantizarse en la BD**: validaciones solo en app son insuficientes bajo concurrencia.
3. **Los reintentos deben diseñarse**: un timeout no significa que el servidor no procesó.
4. **Las pruebas deben representar producción**: volumetría real.
5. **La observabilidad es clave**: detectar p95 creciente antes del incidente.

---

**Documento:** Análisis técnico del incidente Black Friday  
**Sistema:** Brújula Mercadeo  
**Fecha del incidente:** 27 de noviembre de 2026
