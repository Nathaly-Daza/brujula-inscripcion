# Análisis del incidente — Black Friday 27/11/2026

## 1. Resumen ejecutivo

El 27 de noviembre de 2026, entre las 19:00 y las 21:40 (hora Colombia), el sistema de inscripción de **Brújula Mercadeo** presentó fallos de rendimiento bajo la carga generada durante la campaña de Black Friday.

Como consecuencia, se generaron **8.214 contactos duplicados con el mismo correo electrónico**.

El incidente no fue causado por un simple doble clic en el botón de inscripción, como sugirió inicialmente el equipo web (línea 29 del log). La causa fue una combinación de tres problemas técnicos:

1. Una consulta SQL no sargable que operaba sobre una tabla de 1.812.447 registros.
2. Ausencia de una restricción `UNIQUE` sobre el correo electrónico en la base de datos.
3. Reintentos automáticos del cliente sin implementar mecanismos de idempotencia.

Esta combinación provocó un incremento significativo en los tiempos de respuesta, saturación del pool de conexiones y creación de registros duplicados.

El nuevo sistema incorpora medidas a nivel de aplicación, cliente y base de datos para prevenir la repetición de este incidente.

---

## 2. Línea de tiempo del incidente

La siguiente tabla presenta la secuencia cronológica de los acontecimientos y su respectiva evidencia en los logs del sistema.

| Fecha / Hora (UTC-5) | Evento | Evidencia |
|---|---|---|
| 27/11 - 19:00 | Publicación de la influenciadora. El tráfico aumenta de 44 a 2.310 solicitudes por minuto. | Líneas 03, 10 |
| 27/11 - 19:02:11 | Primera petición POST. La consulta de búsqueda de correo tarda 212 ms. | Línea 06 |
| 27/11 - 19:06 | CPU de SQL alcanza el 97% y el pool de conexiones llega a 100/100. | Línea 10 |
| 27/11 - 19:06:12 | Segunda consulta tarda 6.840 ms sobre 1.812.447 filas. | Línea 13 |
| 27/11 - 19:06:17 | El cliente alcanza el timeout de 5 segundos y realiza un reintento con el mismo cuerpo. | Línea 14 |
| 27/11 - 19:06:18 | Se ejecuta el primer INSERT de la petición original y devuelve HTTP 201. | Línea 17 |
| 27/11 - 19:06:23 | El segundo intento realiza nuevamente el escaneo y ejecuta otro INSERT. | Línea 21 |
| 27/11 - 19:06:27 | El tercer intento falla con HTTP 500 por timeout del pool de conexiones. | Línea 22 |
| 27/11 - 19:20 | Se registra un 18% de errores HTTP 5xx y un p95 de 7.120 ms. | Línea 24 |
| 27/11 - 21:40 | Soporte reporta una persona que recibió tres correos de bienvenida. | Línea 25 |
| 28/11 - 08:10 | Se identifican 8.214 correos con más de un contacto creado entre las 19:00 y las 19:45. | Línea 26 |

---

## 3. Análisis de causa raíz

### 3.1. Consulta no sargable sobre 1.812.447 filas

La línea 13 del log muestra la siguiente consulta SQL:

```sql
SELECT TOP 1 Id
FROM Contacto
WHERE LOWER(LTRIM(RTRIM(Correo))) = @p0;
```

El resultado registrado fue:

```text
dur=6840ms
lecturas_logicas=41233
filas=0
```

Adicionalmente, la línea 27 del log, correspondiente al DBA, confirma:

```text
índice IX_Contacto_Correo (Correo) presente;
plan de la consulta de la línea 13:
Clustered Index Scan,
filas leídas=1.812.447
```

**Problema técnico**

Aunque existe un índice `IX_Contacto_Correo` sobre la columna `Correo`, la consulta aplica tres funciones sobre dicha columna:

- `LOWER()`: convierte el correo a minúsculas.
- `LTRIM()`: elimina espacios al inicio.
- `RTRIM()`: elimina espacios al final.

Al envolver la columna indexada en funciones, SQL Server no puede aprovechar directamente el índice B-tree mediante un `Index Seek` para esta búsqueda.

En consecuencia, ejecuta un `Clustered Index Scan`, recorriendo los 1.812.447 registros de la tabla.

Cada búsqueda representa aproximadamente 41.233 lecturas lógicas y puede tardar varios segundos bajo condiciones de alta concurrencia.

**Factor agravante: intercalación de la base de datos**

La línea 28 confirma que la base de datos utiliza la siguiente intercalación:

```text
Modern_Spanish_CI_AS
```

El componente `CI` significa *Case Insensitive*, es decir, que las comparaciones no distinguen entre mayúsculas y minúsculas.

Por lo tanto, aplicar `LOWER()` sobre la columna es redundante desde el punto de vista de la comparación y perjudica el aprovechamiento del índice.

### 3.2. Ausencia de restricción UNIQUE en Contacto.Correo

La línea 28 confirma:

```text
Contacto.Correo sin restricción UNIQUE
```

**Problema técnico**

La implementación original utilizaba el patrón:

1. Consultar si el correo ya existe.
2. Si no existe, insertar un nuevo contacto.

Este patrón, conocido como *check-then-insert*, no garantiza atomicidad.

Bajo condiciones de concurrencia, dos solicitudes pueden ejecutar simultáneamente la consulta, obtener el mismo resultado (correo inexistente) y posteriormente insertar dos registros con el mismo correo.

Al no existir una restricción `UNIQUE`, la base de datos permite ambas operaciones.

Con un tráfico de 2.310 inscripciones por minuto, la probabilidad de que se presenten estas condiciones de carrera aumenta considerablemente.

### 3.3. Reintentos del cliente sin idempotencia

La línea 04 del log indica:

```text
cliente: enviar inscripcion
intento=1
timeoutMs=5000
maxIntentos=3
```

Las líneas 14 y 19 muestran la secuencia de reintentos:

```text
19:06:17.031 timeout 5000ms intento=1;
reintento intento=2 (mismo cuerpo, mismos encabezados)

19:06:22.031 timeout 5000ms intento=2;
reintento intento=3
```

**Problema técnico**

Cuando el cliente no recibe una respuesta dentro de los cinco segundos establecidos, interpreta que la operación falló y vuelve a enviar la petición.

Sin embargo, un timeout no significa necesariamente que el servidor no haya procesado la solicitud original.

En este caso:

1. El cliente envía la primera petición.
2. El servidor continúa procesándola, aunque el cliente alcanza el timeout.
3. El cliente envía nuevamente la misma solicitud.
4. El servidor recibe el reintento como una operación nueva.
5. Ambas solicitudes pueden terminar ejecutando un INSERT.

No existe una `Idempotency-Key` que permita identificar las solicitudes repetidas como una misma operación.

Los INSERT registrados en las líneas 17 y 21 confirman que el servidor creó dos registros para el mismo correo electrónico.

### 3.4. Validación insuficiente en las pruebas de carga

La línea 30 del log registra:

```text
prueba de carga previa en preproducción:
12.000 contactos
2.300 inscripciones/min
POST p95=180ms
sin duplicados
```

**¿Por qué no se detectó el problema?**

La prueba de carga se realizó utilizando una base de datos con únicamente 12.000 contactos, mientras que el entorno productivo tenía 1.812.447 registros.

Esta diferencia de volumetría ocultó el problema de rendimiento.

Con 12.000 registros, el escaneo de la tabla podía completarse en aproximadamente 2 ms. Sin embargo, con más de 1,8 millones de registros y bajo alta concurrencia, la misma operación podía superar los seis segundos.

Por lo tanto, las pruebas anteriores no representaban adecuadamente las condiciones reales de producción.

---

## 4. Hipótesis descartadas

Durante el análisis se evaluaron diferentes explicaciones del incidente.

| Hipótesis | Veredicto | Evidencia y justificación |
|---|---|---|
| Doble clic en el botón (línea 29, equipo web). | ❌ Descartada | Los reintentos son automáticos y están configurados con un timeout de 5.000 ms y máximo de tres intentos. Las inserciones duplicadas presentan una diferencia aproximada de seis segundos, no de milisegundos. |
| Subir el timeout a 30 segundos. | ❌ Descartada | Aumentaría el tiempo de permanencia de las peticiones en el servidor. Con el pool de conexiones saturado, podría incrementar la acumulación de solicitudes. |
| El índice no existe. | ❌ Descartada | La línea 27 confirma que `IX_Contacto_Correo` existe. El problema es que la consulta no puede aprovecharlo debido a las funciones aplicadas sobre la columna. |
| La intercalación distingue entre mayúsculas y minúsculas. | ❌ Descartada | La intercalación `Modern_Spanish_CI_AS` ya ignora las diferencias entre mayúsculas y minúsculas. La función `LOWER()` es redundante. |
| Falta de poder de cómputo. | ❌ Descartada | El servidor dispone de 16 CPUs lógicas y 12,5 GB de RAM. La evidencia apunta a un cuello de botella en la consulta SQL y su ejecución bajo concurrencia. |

---

## 5. Cómo nuestro nuevo sistema evita el incidente

El nuevo sistema incorpora cambios en la estructura de datos, la lógica de negocio, el cliente y las pruebas automatizadas.

### 5.1. Comparación entre el sistema anterior y el nuevo

| Causa raíz | Mitigación implementada | Ubicación en el proyecto |
|---|---|---|
| Consulta no sargable con `LOWER(LTRIM(RTRIM()))`. | Se incorpora una columna `CorreoNormalizado` con índice `UNIQUE`. Las búsquedas utilizan `WHERE CorreoNormalizado = @p0`, permitiendo un `Index Seek`. | `ContactoService.CrearAsync`, `BrujulaDbContext.OnModelCreating` |
| Ausencia de restricción UNIQUE. | Se implementa el índice `UX_Contacto_CorreoNormalizado` con `IsUnique()`. La base de datos rechaza los registros duplicados. | Migración `20261220214731_InitialCreate` |
| Reintentos sin idempotencia. | Si el INSERT falla por violación de unicidad (`SqlException 2627`), se recupera el contacto existente. Si ya existe una autorización del mismo canal dentro de los últimos cinco minutos, no se duplica. | `ContactoService.CrearAsync` |
| Cliente con reintentos automáticos de cinco segundos. | Se establece un timeout de 10 segundos, se eliminan los reintentos automáticos y se deshabilita el botón después de enviar el formulario. | `api/client.ts`, `RegistrationForm.tsx` |
| Pruebas de carga con datos poco representativos. | Se incorporan pruebas contra SQL Server real ejecutado en Docker y se documenta la volumetría esperada. | `tests/Brujula.Api.Tests/ContactosTests.cs` |
| Dependencia de la intercalación para normalizar correos. | El correo se normaliza explícitamente antes de almacenarlo, evitando depender exclusivamente de la intercalación de la base de datos. | `ContactoService` |

### 5.2. Normalización del correo electrónico

El nuevo sistema utiliza una columna específica para almacenar el correo normalizado.

Esto permite separar el valor original del valor utilizado para las búsquedas y restricciones de unicidad.

Ejemplo conceptual:

```text
Correo:
Usuario@Ejemplo.com

CorreoNormalizado:
usuario@ejemplo.com
```

Las consultas se realizan directamente sobre la columna normalizada:

```sql
SELECT TOP 1 Id
FROM Contacto
WHERE CorreoNormalizado = @p0;
```

De esta manera, se evita aplicar funciones sobre la columna indexada y se facilita el uso del índice.

### 5.3. Restricción de unicidad a nivel de base de datos

Se incorpora el índice único:

```text
UX_Contacto_CorreoNormalizado
```

Su configuración mediante Entity Framework Core utiliza:

```csharp
IsUnique()
```

Esta implementación garantiza que la base de datos sea la última barrera de protección contra contactos duplicados.

Incluso si dos solicitudes intentan insertar simultáneamente el mismo correo, únicamente una podrá completar la operación.

### 5.4. Manejo de conflictos de inserción

Cuando se presenta una violación de unicidad, el servicio captura el error SQL correspondiente (`2627`) y recupera el contacto que ya existe.

Esto permite manejar correctamente las solicitudes concurrentes sin generar registros adicionales.

Adicionalmente, se controla la creación de autorizaciones para evitar duplicados del mismo canal dentro de una ventana de cinco minutos.

### 5.5. Mejoras en el cliente

El cliente también incorpora cambios para reducir las solicitudes repetidas:

- Timeout de 10 segundos.
- Eliminación de reintentos automáticos.
- Deshabilitación del botón después del envío.
- Control de solicitudes desde la interfaz.

Estos cambios complementan las protecciones implementadas en el servidor y en la base de datos.

---

## 6. Pruebas y validaciones

Para evitar que el problema vuelva a presentarse, el proyecto contempla pruebas contra una instancia real de SQL Server ejecutada mediante Docker.

La ubicación de las pruebas automatizadas es:

```text
tests/
└── Brujula.Api.Tests/
    └── ContactosTests.cs
```

Las pruebas permiten validar el comportamiento del sistema frente a la creación de contactos y las restricciones de unicidad.

Se busca que las validaciones no dependan exclusivamente de bases de datos pequeñas o entornos de prueba que no representen las condiciones de producción.

---

## 7. Mejoras propuestas a futuro

Aunque el nuevo sistema incorpora medidas para corregir las causas identificadas, existen oportunidades adicionales para fortalecer su rendimiento, escalabilidad y observabilidad.

### 7.1. Pruebas de carga con k6

Implementar pruebas de carga utilizando [k6](https://k6.io/) sobre una base de datos con aproximadamente 1,8 millones de registros.

Objetivos:

- Simular el tráfico esperado durante campañas de alta demanda.
- Evaluar el comportamiento bajo concurrencia.
- Medir tiempos de respuesta p50, p95 y p99.
- Identificar saturación del pool de conexiones.
- Detectar regresiones de rendimiento.

### 7.2. Implementación de Idempotency-Key

Incorporar una clave de idempotencia explícita mediante un encabezado HTTP:

```http
Idempotency-Key: <unique-request-key>
```

Adicionalmente, implementar una tabla `IdempotencyKey` para registrar las operaciones procesadas.

Esto permitiría identificar solicitudes repetidas y devolver el resultado de la operación original sin ejecutarla nuevamente.

### 7.3. Optimización de consultas y caché

Evaluar la implementación de mecanismos de caché para consultar autorizaciones vigentes.

También se podría estudiar el uso de índices cubrientes y estructuras materializadas cuando el patrón de consultas lo justifique.

El objetivo sería reducir las lecturas innecesarias y mejorar los tiempos de respuesta.

### 7.4. Monitoreo de índices

Incorporar revisiones periódicas de los índices utilizados por SQL Server mediante las vistas de administración dinámica:

```sql
sys.dm_db_missing_index_details
```

Esto permitirá identificar oportunidades de optimización en las consultas de mayor frecuencia.

### 7.5. Alertas de rendimiento

Implementar alertas automáticas para detectar degradaciones antes de que afecten a los usuarios.

Umbral propuesto:

```text
POST p95 > 300 ms
```

Cuando el percentil 95 del tiempo de respuesta supere los 300 ms, se deberá generar una alerta para revisar el comportamiento del servicio.

También se recomienda monitorear:

- Porcentaje de errores HTTP 5xx.
- Uso de CPU de SQL Server.
- Ocupación del pool de conexiones.
- Duración de consultas.
- Cantidad de registros duplicados.
- Frecuencia de conflictos de unicidad.

---

## 8. Conclusiones

El incidente de Black Friday evidenció que un sistema puede funcionar correctamente durante las pruebas iniciales y presentar fallos importantes cuando aumenta la volumetría de datos y la concurrencia.

El problema no tuvo una única causa, sino que fue consecuencia de la combinación de deficiencias en la consulta SQL, ausencia de restricciones de integridad y falta de mecanismos de idempotencia.

Las principales lecciones aprendidas son:

1. **Los índices deben poder utilizarse:** no basta con crear un índice si las consultas impiden su aprovechamiento.
2. **La integridad debe garantizarse en la base de datos:** las validaciones realizadas únicamente desde la aplicación no son suficientes ante operaciones concurrentes.
3. **Los reintentos deben diseñarse correctamente:** un timeout no significa que la operación original no se haya ejecutado.
4. **Las pruebas deben representar producción:** es indispensable validar el rendimiento con volúmenes de datos similares a los reales.
5. **La observabilidad es fundamental:** detectar incrementos en los tiempos de respuesta permite actuar antes de que se conviertan en incidentes.

**Resultado esperado:** un sistema de inscripciones más consistente, con protección contra duplicados, consultas optimizadas y mejores mecanismos de control frente a escenarios de alta demanda.

---

## 9. Referencias técnicas

- [Microsoft SQL Server — Index Architecture and Design Guide](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-index-design-guide)
- [Microsoft SQL Server — Database Engine Error 2627](https://learn.microsoft.com/en-us/sql/relational-databases/replication/mssql-eng002627)
- [Microsoft EF Core — Indexes](https://learn.microsoft.com/en-us/ef/core/modeling/indexes)
- [Microsoft EF Core — Handling Concurrency Conflicts](https://learn.microsoft.com/en-us/ef/core/saving/concurrency)
- [k6 — Load Testing](https://grafana.com/docs/k6/latest/)

---

**Documento:** Análisis técnico del incidente Black Friday  
**Sistema:** Brújula Mercadeo  
**Fecha del incidente:** 27 de noviembre de 2026  
**Fecha del análisis:** 28 de noviembre de 2026  
**Estado:** Análisis de causa raíz y mitigaciones documentadas.