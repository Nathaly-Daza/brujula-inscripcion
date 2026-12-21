# Registro de riesgos técnicos — DS-FS-20261218-yzji

## Metodología

- **Probabilidad:** Baja / Media / Alta
- **Impacto:** Bajo / Medio / Alto / Crítico
- **Prioridad:** Probabilidad × Impacto

## Matriz de riesgos técnicos

| # | Riesgo | Probabilidad | Impacto | Mitigación actual | Mitigación futura |
|---|---|---|---|---|---|
| R-01 | Regresión de rendimiento: consulta nueva use `LOWER(Correo)` y vuelva a hacer scan | Media | Alto | Índice UNIQUE sobre `CorreoNormalizado` (D-03). Documentado | k6 en CI. Alertas de query plan |
| R-02 | Condición de carrera en POST concurrente: dos inserts simultáneos del mismo correo | Baja | Medio | `SqlException 2627/2601` capturado con reintento (D-21). UNIQUE en BD | `Idempotency-Key` explícita |
| R-03 | Crecimiento de `Autorizacion`: 3% mensual, +430K filas en 12 meses | Alta | Medio | Índice `(ContactoId, Canal, FechaUtc)`. Keyset en GET | Particionamiento si > 10M |
| R-04 | Fuga de datos por logs: `Correo` completo en logs de excepción | Baja | Crítico | DTOs solo `CorreoEnmascarado`. No se loggea `req.Correo` | Sanitizer en `ILogger` |
| R-05 | Autenticación simulada bypasseada (`demo-token-2026` es público) | Media | Medio | Documentado (D-06). No se imprime en UI. Endpoint GET valida header | JWT real + IdentityServer |
| R-06 | Enmascarado insuficiente para correos cortos (`ab@correo.com` → `axxxxb@correo.com`) | Baja | Medio | `Enmascarador` maneja longitudes cortas | Revisar con DPO |
| R-07 | Revocatoria no implementada en pantalla de audiencia | Baja | Medio | Documentado en DECISIONES ("lo que quedó fuera") | Endpoint `POST /api/contactos/{id}/revocar` con auth PD |
| R-08 | Pérdida de datos en Docker: `docker compose down -v` borra volumen | Baja | Alto | Volumen `brujula_sql_data` nombrado y persistente | Backup automático con `BACKUP DATABASE` |
| R-09 | CORS mal configurado en producción | Media | Medio | CORS a `localhost:5173` en dev | CORS por entorno |
| R-10 | `CorreoNormalizado` diverge de `Correo` por bug de normalización | Baja | Alto | Normalización en un solo punto (`CrearAsync`) | Tests de normalización en CI |
| R-11 | `dotnet-ef` 10 con runtime 11: warning persistente | Baja | Bajo | Deuda controlada | `dotnet tool update --global dotnet-ef` a 11.x |
| R-12 | Falta de tests E2E | Media | Medio | Vitest cubre validación + envío + accesibilidad | Playwright |
| R-13 | N+1 queries en GET con filtro canal | Media | Medio | Filtro precomputado en lista de IDs (D-22) | Pruebas con volumen real |
| R-14 | Correos/celulares en ChangeTracker | Baja | Bajo | `AsNoTracking()` en `ListarAsync` | Revisión periódica |
| R-15 | Regresión de tests al cambiar reglas (ej: consentimiento) | Media | Bajo | Tests actualizados en Sprint A: `getByRole`, checkbox explícito | Tests paramétricos |

## Riesgos de seguridad y cumplimiento (Ley 1581 de 2012)

| # | Riesgo | Cumplimiento | Mitigación |
|---|---|---|---|
| S-01 | No se puede demostrar autorización en fecha pasada | Art. 9, Ley 1581 | Tabla `Autorizacion` append-only. `Tipo` + `FechaUtc` + `Id` permiten reconstruir estado |
| S-02 | Datos completos viajan al navegador | Principio de seguridad | Enmascarado en servidor (D-05, D-15) |
| S-03 | Autorización no incluye versión de política | Art. 9 | Cada `Autorizacion` incluye `VersionPolitica` y `Campana` |
| S-04 | Reintentos crean autorizaciones duplicadas | Principio de finalidad | Reintento + `canalesYaOtorgados` por campaña en `CrearAsync` |
| S-05 | Datos personales en logs | Principio de confidencialidad | No se loggea `req.Correo` |
| S-06 | **Contraseña histórica `sa` en Git**: [credencial anterior expuesta; valor omitido] quedó en commits anteriores | Alta | **Rotada a una credencial local nueva, no publicada** (D-20). Archivos actuales leen de `.env` (ignorado por Git). Documentado | `git filter-repo` para reescribir historial. En producción: rotar por `ALTER LOGIN sa` sin recrear contenedor |

### Consideraciones adicionales

La implementación técnica no reemplaza la revisión jurídica/organizacional. Se recomienda mantener evidencia verificable de autorizaciones, versiones de política, fechas, canales, solicitudes de consulta/actualización/rectificación/supresión, control de acceso y procedimientos de incidentes.

## Riesgos de negocio

| # | Riesgo | Impacto | Mitigación |
|---|---|---|---|
| B-01 | Repetición del incidente del Black Friday | Reputacional, legal | Mitigaciones técnicas (D-03, D-08, D-11, D-21) + pruebas de carga reales |
| B-02 | Nuevos canales de comunicación (SMS) | Medio | `GUIA-EXTENSION.md` documenta cómo agregar SMS |
| B-03 | Migración de 1.8M contactos | Alto | Fuera de alcance del corte. Requiere plan específico |

## Priorización

**Alta:**
- R-01 (regresión rendimiento)
- R-04 (fuga en logs)
- R-08 (pérdida de datos Docker)
- R-10 (divergencia normalización)
- B-01 (repetición incidente)
- B-03 (migración 1.8M)

**Media:**
- R-02, R-03, R-05, R-07, R-09, R-12, R-13

**Baja:**
- R-06, R-11, R-14, R-15

## Plan de seguimiento

| Actividad | Objetivo | Frecuencia |
|---|---|---|
| Revisión de queries e índices | Prevenir regresiones | Cada cambio de acceso a datos |
| Pruebas de carga | Validar concurrencia | Antes de campañas pico |
| Revisión de logs | Evitar exposición de datos | Cada versión + periódico |
| Validación auth/permisos | Reducir accesos no autorizados | Cada despliegue |
| Verificación de backups | Garantizar recuperación | Periódico |
| Revisión de cumplimiento | Verificar Ley 1581 | Periódico + cambios normativos |
| Actualización de riesgos | Incorporar nuevos / cerrar mitigados | Cada versión mayor |

## Conclusión

Las medidas implementadas reducen los riesgos críticos, especialmente duplicación de contactos, normalización de correos y exposición de información personal. Permanecen actividades pendientes antes de producción: autenticación real, secretos en gestor, pruebas de carga con volumen real, backups automáticos.

---

**Proyecto:** Brújula Mercadeo  
**Identificador:** DS-FS-20261218-yzji  
**Versión:** 1.0  
**Fecha:** Diciembre de 2026
