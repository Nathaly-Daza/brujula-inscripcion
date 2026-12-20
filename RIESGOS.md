# Registro de riesgos técnicos — DS-FS-20261218-yzji

## 1. Objetivo

Este documento identifica, clasifica y registra los principales riesgos técnicos, de seguridad, cumplimiento y negocio asociados al sistema **Brújula Mercadeo**.

Su propósito es establecer las medidas de mitigación existentes, identificar posibles vulnerabilidades y definir acciones futuras para reducir la probabilidad de ocurrencia de incidentes y su impacto sobre la operación del sistema.

## 2. Metodología de evaluación

Los riesgos se clasifican utilizando los siguientes criterios:

| Criterio | Clasificación |
|---|---|
| **Probabilidad** | Baja / Media / Alta |
| **Impacto** | Bajo / Medio / Alto / Crítico |
| **Prioridad** | Resultado de la combinación entre probabilidad e impacto |

La prioridad representa el nivel de atención que requiere cada riesgo, considerando tanto la posibilidad de ocurrencia como sus consecuencias.

---

## 3. Matriz de riesgos técnicos

| # | Riesgo | Probabilidad | Impacto | Mitigación actual | Mitigación futura |
|---|---|---|---|---|---|
| R-01 | Regresión de rendimiento: una consulta nueva utiliza `LOWER(Correo)` y vuelve a provocar un escaneo completo de la tabla. | Media | Alto | Índice `UNIQUE` sobre `CorreoNormalizado`. Documentación en `DECISIONES.md`, decisión D-03. | Incorporar pruebas de carga con k6 en CI y alertas sobre cambios en los planes de ejecución SQL. |
| R-02 | Condición de carrera en solicitudes POST concurrentes: dos operaciones insertan simultáneamente el mismo correo. | Baja | Medio | Captura de `SqlException 2627` y recuperación del contacto existente. Restricción `UNIQUE` en la base de datos. | Implementar `Idempotency-Key` explícita para controlar reintentos de larga duración. |
| R-03 | Crecimiento de la tabla `Autorizacion`: incremento estimado del 3% mensual, con aproximadamente 430.000 filas adicionales en 12 meses. | Alta | Medio | Índice compuesto `(ContactoId, Canal, FechaUtc)` y paginación mediante Keyset Pagination en GET. | Evaluar particionamiento por año si la tabla supera los 10 millones de registros. |
| R-04 | Exposición de datos personales en logs: el correo electrónico completo podría aparecer en registros de excepciones. | Baja | Crítico | Los DTOs de respuesta únicamente contienen `CorreoEnmascarado`. No se registra `req.Correo` en los logs. | Incorporar revisión automatizada de logs en CI y un mecanismo de sanitización mediante `ILogger`. |
| R-05 | Bypass de autenticación simulada: el token público `demo-token-2026` puede ser utilizado por cualquier persona que lo conozca. | Media | Medio | Autenticación simulada documentada en `DECISIONES.md`, decisión D-06. El endpoint GET valida el encabezado correspondiente. | Implementar JWT real y un proveedor de identidad como IdentityServer en producción. |
| R-06 | Enmascaramiento insuficiente para correos electrónicos de longitud corta. Ejemplo: `ab@correo.com` podría generar `axxxxb@correo.com`. | Baja | Medio | `Enmascarador.EnmascararCorreo` contempla el manejo de longitudes cortas. | Revisar con el responsable de protección de datos (DPO) si el nivel de enmascaramiento actual resulta aceptable. |
| R-07 | Revocatoria de autorizaciones no implementada. | Baja | Medio | Funcionalidad pendiente documentada en `DECISIONES.md`. | Implementar `POST /api/contactos/{id}/revocar` con autenticación y autorización para el personal responsable de Protección de Datos. |
| R-08 | Pérdida de información en Docker: ejecutar `docker compose down -v` elimina el volumen de datos. | Baja | Alto | El volumen `brujula_sql_data` tiene nombre explícito y persiste entre ejecuciones normales de los contenedores. | Implementar copias de seguridad automáticas mediante `BACKUP DATABASE`. |
| R-09 | Configuración incorrecta de CORS en producción. | Media | Medio | CORS restringido a `localhost:5173` durante el desarrollo. | Configurar los orígenes permitidos de acuerdo con cada entorno. |
| R-10 | Divergencia entre `CorreoNormalizado` y `Correo` por errores en el proceso de normalización. | Baja | Alto | La normalización se realiza en un único punto del flujo: `CrearAsync`. | Incorporar pruebas automatizadas de normalización en CI. |
| R-11 | Incompatibilidad de versiones entre `dotnet-ef` 10 y runtime 11, generando una advertencia persistente. | Baja | Bajo | Situación documentada como deuda técnica controlada. | Actualizar la herramienta global mediante `dotnet tool update --global dotnet-ef` a una versión 11.x compatible. |
| R-12 | Contraseña `sa` definida directamente en los tests. | Media | Bajo | Se utiliza una base de datos local de pruebas, sin información real. | Gestionar las credenciales mediante `dotnet user-secrets` o variables de entorno. |
| R-13 | Ausencia de pruebas de interfaz de usuario end-to-end. | Media | Medio | Las pruebas de Vitest cubren validaciones y envío de formularios. | Incorporar Playwright para automatizar los flujos completos de usuario. |
| R-14 | Posible problema N+1 en consultas GET con filtros por canal. | Media | Medio | Se realizaron validaciones iniciales con conjuntos de datos pequeños. | Ejecutar pruebas de rendimiento con volúmenes de datos representativos de producción. |
| R-15 | Exposición innecesaria de correos electrónicos y números celulares en el ChangeTracker de Entity Framework. | Baja | Bajo | Se utiliza `AsNoTracking()` en `ListarAsync`. | Realizar revisiones periódicas de las consultas y del seguimiento de entidades. |

---

## 4. Riesgos de seguridad y cumplimiento — Ley 1581 de 2012

Esta sección identifica los riesgos asociados al tratamiento de datos personales y al cumplimiento de los principios establecidos en la Ley 1581 de 2012 de Colombia.

| # | Riesgo | Referencia de cumplimiento | Mitigación actual |
|---|---|---|---|
| S-01 | Imposibilidad de demostrar si existía una autorización en una fecha pasada. | Artículo 9 — Autorización del titular. | Tabla `Autorizacion` con registros de solo adición (*append-only*). El campo `Tipo` permite reconstruir el estado histórico de las autorizaciones. |
| S-02 | Los datos personales completos viajan al navegador del usuario. | Principio de seguridad. | Enmascaramiento realizado en el servidor. Los DTOs de respuesta no contienen los campos completos de información personal. |
| S-03 | Las autorizaciones no incluyen la versión de la política aceptada. | Artículo 9 — Autorización del titular. | Cada registro de `Autorizacion` incluye los campos `VersionPolitica` y `Campana`. |
| S-04 | Los reintentos de solicitudes pueden generar autorizaciones duplicadas. | Principio de finalidad. | Se implementa una ventana de cinco minutos en `CrearAsync` para evitar duplicaciones de autorizaciones del mismo canal. |
| S-05 | Exposición de datos personales mediante registros de aplicación (logs). | Principio de confidencialidad. | No se registra `req.Correo` en los logs de aplicación. |

### 4.1. Consideraciones adicionales de cumplimiento

Las medidas descritas contribuyen a reducir los riesgos asociados al tratamiento de datos personales. Sin embargo, la implementación técnica no reemplaza la revisión jurídica y organizacional necesaria para garantizar el cumplimiento integral de la normativa.

Se recomienda mantener evidencia verificable de:

- Las autorizaciones otorgadas por los titulares.
- La versión de la política de tratamiento de datos aceptada.
- La fecha y el canal mediante el cual se obtuvo la autorización.
- Las solicitudes de consulta, actualización, rectificación y supresión.
- Los mecanismos de control de acceso a la información.
- Los procedimientos de atención de incidentes relacionados con datos personales.

---

## 5. Riesgos de negocio

| # | Riesgo | Impacto | Mitigación |
|---|---|---|---|
| B-01 | Repetición del incidente ocurrido durante Black Friday, con generación de contactos duplicados y degradación del servicio. | Reputacional y legal. | Aplicación de las mitigaciones técnicas documentadas, restricciones de unicidad, control de concurrencia y pruebas de carga con volúmenes de datos reales. |
| B-02 | Incorporación de nuevos canales de comunicación, como SMS, que requieran modificaciones en el modelo actual. | Medio. | El documento `GUIA-EXTENSION.md` describe el procedimiento para incorporar nuevos canales, incluyendo SMS. |
| B-03 | Migración de aproximadamente 1,8 millones de contactos desde el sistema anterior. | Alto. | Actividad fuera del alcance de este corte. Se requiere un plan de migración específico que contemple validación, normalización, integridad y conciliación de registros. |

---

## 6. Priorización y recomendaciones

A partir de los riesgos identificados, se establecen las siguientes prioridades de atención:

### Prioridad alta

Riesgos que requieren especial seguimiento debido a su impacto potencial:

- **R-01:** Regresión de rendimiento en consultas SQL.
- **R-04:** Posible exposición de información personal en logs.
- **R-10:** Inconsistencias en la normalización de correos.
- **R-08:** Pérdida de información por eliminación de volúmenes Docker.
- **B-01:** Repetición del incidente de Black Friday.
- **B-03:** Migración de aproximadamente 1,8 millones de contactos.

### Prioridad media

Riesgos que requieren seguimiento y mejoras planificadas:

- **R-02:** Condiciones de carrera en solicitudes concurrentes.
- **R-03:** Crecimiento de la tabla de autorizaciones.
- **R-05:** Autenticación simulada.
- **R-07:** Revocatoria de autorizaciones.
- **R-09:** Configuración de CORS.
- **R-13:** Ausencia de pruebas end-to-end.
- **R-14:** Posibles consultas N+1.

### Prioridad baja

Riesgos que cuentan con controles iniciales o cuyo impacto es limitado:

- **R-06:** Enmascaramiento de correos cortos.
- **R-11:** Advertencia de compatibilidad de herramientas.
- **R-12:** Credenciales de pruebas.
- **R-15:** Información personal en el ChangeTracker.

*Nota: Esta clasificación es cualitativa y representa una agrupación inicial para facilitar el seguimiento. No sustituye una matriz cuantitativa de riesgo con valores numéricos definidos.*

---

## 7. Plan de seguimiento

Se recomienda realizar revisiones periódicas del registro de riesgos para verificar que las mitigaciones continúen siendo efectivas.

Las actividades sugeridas son:

| Actividad | Objetivo | Frecuencia sugerida |
|---|---|---|
| Revisión de consultas SQL e índices. | Prevenir regresiones de rendimiento. | En cada cambio relevante de acceso a datos. |
| Pruebas de carga. | Validar el comportamiento bajo alta concurrencia. | Antes de campañas de alto tráfico. |
| Revisión de logs. | Evitar exposición de datos personales. | En cada versión y periódicamente. |
| Validación de permisos y autenticación. | Reducir accesos no autorizados. | En cada despliegue. |
| Verificación de copias de seguridad. | Garantizar recuperación de información. | Periódicamente. |
| Revisión de cumplimiento. | Verificar controles relacionados con datos personales. | Periódicamente y ante cambios normativos. |
| Actualización de riesgos. | Incorporar nuevos riesgos y cerrar los mitigados. | En cada versión importante. |

---

## 8. Conclusión

El registro de riesgos permite identificar los principales puntos de atención del sistema Brújula Mercadeo y establecer medidas preventivas para garantizar su estabilidad, seguridad y continuidad operativa.

El análisis evidencia que los riesgos no se limitan al rendimiento de la aplicación. También incluyen aspectos relacionados con la protección de datos personales, la integridad de la información, la autenticación, la infraestructura y la evolución del negocio.

Las medidas implementadas en este corte reducen varios de los riesgos identificados, especialmente aquellos relacionados con la duplicación de contactos, la normalización de correos y la exposición de información personal.

No obstante, permanecen actividades pendientes que deberán abordarse antes de considerar el sistema preparado para un entorno de producción de alta demanda.

**Estado general:** riesgos identificados, controles iniciales documentados y acciones futuras definidas.

---

**Proyecto:** Brújula Mercadeo  
**Identificador:** DS-FS-20261218-yzji  
**Documento:** Registro de riesgos técnicos  
**Versión:** 1.0  
**Fecha:** Diciembre de 2026  
**Estado:** Documentado