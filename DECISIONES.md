# Registro de decisiones — DS-FS-20261218-yzji

**Inicio:** 2026-12-20 17:30 (hora Colombia) · **Fin de la Parte 1:** 2026-12-20 18:00 · **Fin:** 2026-12-20 19:30 (hora Colombia)

Este documento registra los supuestos, decisiones técnicas, alternativas evaluadas, consecuencias y aspectos que quedaron fuera del corte vertical del sistema de inscripción de Brújula Mercadeo S.A.S.

## Supuestos

| # | Supuesto | Por qué lo asumí | Qué cambiaría si es falso |
|---|---|---|---|
| S-01 | Las campañas activas son `BF-2026` y `NAV-2026`. | El enunciado las lista como campañas activas. | Se necesitaría un endpoint `GET /api/campanas` o una tabla `Campana`. |
| S-02 | La versión de política vigente es `PTD-2026-03`. | El enunciado la marca como vigente desde el 1/03/2026. | Se necesitaría una tabla `Politica` con vigencias históricas. |
| S-03 | Las ciudades son las seis listadas. | El enunciado las da como ciudades disponibles en el formulario. | Se necesitaría una tabla `Ciudad` o un endpoint para consultarlas. |
| S-04 | Los celulares colombianos empiezan por 3 y tienen 10 dígitos. | El enunciado indica “10 dígitos que empiezan por 3”. | Se necesitaría una validación internacional basada en E.164. |
| S-05 | La revocatoria la registra Protección de Datos desde otro sistema. | El glosario lo indica explícitamente. | Se necesitaría un endpoint `POST /api/contactos/{id}/revocar` con autenticación para Protección de Datos. |
| S-06 | El formato de fecha de las respuestas JSON es ISO-8601 UTC. | Es el comportamiento predeterminado de `System.Text.Json`. | Se necesitaría formatear la fecha para la zona local en el cliente, como ya se hace. |
| S-07 | El correo se normaliza con `Trim().ToLowerInvariant()`. | El glosario indica que debe tratarse sin importar mayúsculas ni espacios. | Se necesitaría una normalización más amplia, por ejemplo NFKC. No se deben asumir equivalencias de alias específicas de proveedores. |
| S-08 | La sesión del analista se simula con un token fijo. | El requisito 6 permite “autenticación simulada”. | Se necesitaría integrar un proveedor de identidad o implementar JWT real. |

## Decisiones

### D-01. Stack backend

- **Tema:** stack.
- **Contexto:** el enunciado permite .NET 8 o superior. Según la evaluación del proyecto, .NET 8 ya no era la versión objetivo por su ciclo de soporte.
- **Alternativas consideradas:** .NET 8, .NET 10 LTS y .NET 11.
- **Decisión:** .NET 11, disponible en el entorno de desarrollo.
- **Justificación:** está instalado, corresponde a la versión disponible en el entorno y el enunciado permite “8 o superior”.
- **Consecuencias:** el evaluador debe disponer del SDK compatible con .NET 11 para compilar el proyecto.
- **Dónde se ve:** `Brujula.sln`, `Brujula.Api.csproj`.

### D-02. SQL Server en Docker

- **Tema:** operación.
- **Contexto:** el sistema original falló durante Black Friday por un scan de 1,8 millones de filas. Se requiere un entorno reproducible que el evaluador pueda levantar con pocos comandos.
- **Alternativas consideradas:** LocalDB y Docker con SQL Server 2022.
- **Decisión:** Docker con SQL Server 2022 Developer y SSMS para administración.
- **Justificación:** Docker permite reproducir el entorno, la contraseña de `sa` se configura localmente y SSMS continúa disponible como interfaz gráfica.
- **Consecuencias:** requiere Docker Desktop en ejecución. Los datos se conservan en un volumen nombrado.
- **Dónde se ve:** `docker-compose.yml`, `.env`.

### D-03. Correo normalizado con restricción UNIQUE

- **Tema:** datos.
- **Contexto:** el incidente registró 8.214 duplicados. El análisis del sistema anterior indica que `Contacto.Correo` no tenía una restricción `UNIQUE`.
- **Alternativas consideradas:**
  1. Aplicar `LOWER(LTRIM(RTRIM()))` en cada consulta, lo que puede impedir el uso eficiente de un índice convencional.
  2. Mantener una columna `CorreoNormalizado` con índice único.
- **Decisión:** columna `CorreoNormalizado` con índice `UNIQUE`; se normaliza al escribir.
- **Justificación:** la consulta `WHERE CorreoNormalizado = @p0` puede aprovechar el índice y la restricción única protege la integridad ante inserciones concurrentes.
- **Consecuencias:** todos los flujos de escritura deben aplicar la misma normalización.
- **Dónde se ve:** `ContactoService.CrearAsync`, `BrujulaDbContext.OnModelCreating`.

### D-04. Autorizaciones de solo inserción (append-only)

- **Tema:** datos y cumplimiento legal.
- **Contexto:** la Ley 1581 de 2012 establece obligaciones relacionadas con la autorización y el tratamiento de datos personales. El sistema debe poder demostrar qué tenía autorizado cada persona, en qué fecha, bajo qué política y campaña.
- **Alternativas consideradas:**
  1. Guardar un booleano como `autorizado_correo` en `Contacto`.
  2. Mantener una tabla de eventos `Autorizacion` de solo inserción.
- **Decisión:** tabla `Autorizacion` append-only. El estado vigente se determina a partir del último evento por contacto y canal.
- **Justificación:** conserva la trazabilidad y permite reconstruir el estado histórico de las autorizaciones.
- **Consecuencias:** aumenta el volumen de registros (4,6 millones en la volumetría descrita). Se mitiga mediante el índice `(ContactoId, Canal, FechaUtc DESC)`.
- **Dónde se ve:** `Models/Autorizacion.cs`, `BrujulaDbContext.cs`.

### D-05. Enmascaramiento en el servidor

- **Tema:** seguridad.
- **Contexto:** el requisito 6 establece que el correo y el celular completos no deben salir del servidor hacia la pantalla de audiencia.
- **Alternativas consideradas:**
  1. Enmascarar los datos en el cliente.
  2. Enmascarar en el servidor y utilizar DTOs que no incluyan los valores completos.
- **Decisión:** enmascaramiento en el servidor mediante `ContactoAudienciaDto`.
- **Justificación:** enmascarar únicamente en el cliente no cumple el requisito, porque los datos completos ya habrían viajado al navegador.
- **Consecuencias:** la analista no puede consultar los datos completos desde la pantalla de audiencia.
- **Dónde se ve:** `Dtos/ContactoAudienciaDto.cs`, `Services/Enmascarador.cs`.

### D-06. Autenticación simulada

- **Tema:** seguridad.
- **Contexto:** el requisito 6 permite una “autenticación simulada y documentada”.
- **Alternativas consideradas:** JWT real con un proveedor de identidad y token fijo en el encabezado `Authorization: Bearer`.
- **Decisión:** token fijo `Bearer demo-token-2026`, almacenado en `sessionStorage` y validado en `GET /api/contactos`.
- **Justificación:** el enunciado permite la simulación y una solución de identidad real queda fuera del alcance del corte vertical.
- **Consecuencias:** no constituye autenticación apta para producción. La limitación queda documentada en `RIESGOS.md`.
- **Dónde se ve:** `Controllers/ContactosController.cs`, `AudienceScreen.tsx`.

### D-07. Paginación keyset

- **Tema:** rendimiento.
- **Contexto:** `GET /api/contactos` debe mantener un p95 ≤ 500 ms para cualquier filtro y página, sobre un conjunto de 1,8 millones de contactos.
- **Alternativas consideradas:**
  1. `OFFSET/FETCH`, cuyo costo puede aumentar en páginas profundas.
  2. Paginación keyset por `Id`, utilizando `WHERE Id > @lastId`.
- **Decisión:** paginación keyset por `Id`.
- **Justificación:** evita tener que recorrer y descartar grandes cantidades de filas para llegar a páginas profundas.
- **Consecuencias:** el cliente recibe un `nextCursor` en cada respuesta y debe enviarlo para continuar.
- **Dónde se ve:** `ContactoService.ListarAsync`.

### D-08. Idempotencia natural mediante UNIQUE y recuperación

- **Tema:** rendimiento y datos.
- **Contexto:** el incidente registró 8.214 duplicados asociados a reintentos después de timeouts.
- **Alternativas consideradas:**
  1. `Idempotency-Key` mediante una tabla de claves.
  2. Ventana de tiempo en memoria.
  3. Restricción `UNIQUE` sobre `CorreoNormalizado` y recuperación del registro existente cuando ocurre un conflicto.
- **Decisión:** utilizar la alternativa 3. Al insertar un contacto, si falla la restricción única, se recupera el registro existente. Para `Autorizacion`, se contempla una ventana de cinco minutos cuando ya existe una concesión del mismo canal y campaña.
- **Justificación:** la base de datos garantiza la unicidad incluso ante concurrencia y evita introducir una tabla adicional de claves para el alcance actual.
- **Consecuencias:** se debe capturar y distinguir correctamente la excepción de duplicidad, por ejemplo `DbUpdateException` con `SqlException.Number == 2627`. También se deben contemplar los conflictos de índice único que SQL Server reporte con el código correspondiente.
- **Dónde se ve:** `ContactoService.CrearAsync` (manejo de excepción y `yaOtorgado`).

### D-09. Pruebas de integración contra SQL Server real

- **Tema:** pruebas.
- **Contexto:** EF InMemory y SQLite no reproducen exactamente el comportamiento de SQL Server para restricciones únicas, tipos `nvarchar`, intercalación ni restricciones `CHECK`.
- **Alternativas consideradas:** EF InMemory, SQLite in-memory y SQL Server en Docker.
- **Decisión:** SQL Server real en Docker con una base separada llamada `BrujulaTest`.
- **Justificación:** permite verificar las restricciones y el comportamiento del motor utilizado por la aplicación.
- **Consecuencias:** las pruebas requieren Docker en ejecución.
- **Dónde se ve:** `tests/Brujula.Api.Tests/ContactosTests.cs`.

### D-10. Sin despliegue en la nube

- **Tema:** operación.
- **Contexto:** el enunciado indica explícitamente que no se espera un despliegue en la nube.
- **Alternativas consideradas:** Azure App Service con Azure SQL y ejecución local.
- **Decisión:** ejecución local con Docker.
- **Justificación:** el despliegue en la nube no es un entregable solicitado y habría aumentado el tiempo de implementación.
- **Dónde se ve:** `README.md`.

### D-11. Cliente sin reintentos automáticos

- **Tema:** rendimiento y experiencia de usuario.
- **Contexto:** el cliente del sistema anterior tenía `timeoutMs=5000` y `maxIntentos=3`.
- **Alternativas consideradas:**
  1. Aumentar el timeout a 30 segundos.
  2. Deshabilitar los reintentos automáticos, bloquear el botón después del envío y establecer un timeout de 10 segundos.
- **Decisión:** alternativa 2. El formulario deshabilita el botón después del envío, no realiza reintentos automáticos y utiliza un timeout de 10 segundos.
- **Justificación:** los reintentos automáticos con el mismo cuerpo de solicitud formaron parte del incidente.
- **Consecuencias:** si falla la red, el usuario debe decidir si vuelve a intentar. Un timeout no garantiza que el servidor no haya procesado la solicitud; por eso, una futura mejora debería incorporar idempotencia explícita.
- **Dónde se ve:** `api/client.ts`, `RegistrationForm.tsx`.

### D-12. Pruebas contra SQL Server real y no InMemory

- **Tema:** pruebas.
- **Contexto:** la restricción `UNIQUE` sobre `CorreoNormalizado` es una mitigación central del incidente y EF InMemory no reproduce esa garantía.
- **Alternativas consideradas:** EF InMemory, SQLite in-memory y SQL Server real en Docker.
- **Decisión:** SQL Server real en Docker con base separada `BrujulaTest`.
- **Justificación:** permite probar la restricción única y el comportamiento de intercalación del motor real.
- **Consecuencias:** las pruebas requieren Docker en ejecución.
- **Dónde se ve:** `tests/Brujula.Api.Tests/ContactosTests.cs`.

### D-13. Contraseña `sa` definida directamente en las pruebas (deuda controlada)

- **Tema:** seguridad.
- **Contexto:** por restricciones de tiempo, la contraseña de `sa` para la base de datos de pruebas quedó definida en el código.
- **Alternativas consideradas:** variable de entorno, user-secrets o valor hardcodeado.
- **Decisión:** mantener el valor hardcodeado únicamente para el entorno local de pruebas, dejando registrada la deuda técnica.
- **Justificación:** la base está destinada a pruebas locales y no debe utilizarse en producción.
- **Consecuencias:** antes de integrar las pruebas en un entorno compartido, se debe mover el secreto a una variable de entorno o un gestor de secretos.
- **Dónde se ve:** `ContactosTests.cs`.

### D-14. Paginación keyset por Id con cursor

- **Tema:** rendimiento.
- **Contexto:** `GET` debe mantener un p95 ≤ 500 ms para cualquier página sobre 1,8 millones de contactos.
- **Alternativas consideradas:** `OFFSET/FETCH` y keyset por `Id`.
- **Decisión:** keyset por `Id`, con `nextCursor`.
- **Justificación:** evita el costo creciente de saltar filas en páginas profundas.
- **Consecuencias:** el cliente solicita la siguiente página mediante `?cursor=<ultimoId>`.
- **Dónde se ve:** `ContactoService.ListarAsync`.

### D-15. DTOs de audiencia que excluyen los datos completos

- **Tema:** seguridad.
- **Contexto:** el requisito 6 establece que el correo y el celular completos no deben salir del servidor hacia la pantalla de audiencia.
- **Alternativas consideradas:** enmascarar en el cliente o enmascarar en el servidor.
- **Decisión:** utilizar DTOs `ContactoAudienciaDto` con `CorreoEnmascarado` y `CelularEnmascarado`.
- **Justificación:** si los datos completos viajan al navegador, pueden quedar expuestos en herramientas de desarrollo, logs o caché.
- **Consecuencias:** la pantalla de audiencia solo recibe los valores enmascarados. El acceso a los datos completos debe limitarse a los sistemas y roles autorizados.
- **Dónde se ve:** `Dtos/ContactoAudienciaDto.cs`, `Enmascarador.cs`.

### D-16. Auditoría de accesibilidad WCAG 2.2 AA

- **Tema:** pruebas y accesibilidad.
- **Contexto:** el requisito 6 solicita accesibilidad WCAG 2.2 AA en Chrome, Edge y Firefox.
- **Alternativas consideradas:** Lighthouse manual, axe-core vía CDN y `@axe-core/react`.
- **Decisión:** ejecutar axe-core vía CDN sobre el DOM renderizado y establecer `lang="es"` en `index.html`.
- **Justificación:** axe-core permite realizar una auditoría automatizada sin añadir dependencias al proceso de compilación.
- **Resultado registrado:** cero violaciones en `/` y `/audiencia`.
- **Dónde se ve:** `index.html` y resultado de la auditoría en la consola.

> La auditoría automatizada es complementaria: no sustituye las pruebas manuales de teclado, foco, lectores de pantalla, contraste y flujos completos.

### D-17. Selectores de pruebas: `getByRole` en lugar de `getByLabelText`

- **Tema:** pruebas.
- **Contexto:** `getByLabelText(/correo/i)` falla porque coincide con dos elementos: el input y el checkbox “Correo electrónico”.
- **Alternativas consideradas:** utilizar `getByLabelText` con una expresión más específica o `getByRole('textbox', { name: /correo/i })`.
- **Decisión:** utilizar `getByRole('textbox', { name: /correo/i })`.
- **Justificación:** `getByRole` es una práctica recomendada de Testing Library y verifica que el elemento tenga un rol semántico accesible.
- **Consecuencias:** las pruebas detectan si el input pierde su semántica o nombre accesible.
- **Dónde se ve:** `RegistrationForm.test.tsx`.

### D-18. Estilos con CSS puro y variables

- **Tema:** diseño.
- **Contexto:** se necesita una interfaz profesional sin añadir dependencias al proceso de compilación.
- **Alternativas consideradas:** Tailwind CSS, CSS Modules y CSS puro con variables.
- **Decisión:** CSS puro con variables definidas en `:root`.
- **Justificación:** el corte vertical contiene dos pantallas. Tailwind añadiría configuración y dependencias que no son necesarias para este alcance.
- **Consecuencias:** si el proyecto crece a cinco o más pantallas, se puede evaluar una migración a CSS Modules o Tailwind.
- **Dónde se ve:** `index.css`, `App.css`, `components/*.css`.

### D-19. Verificación rápida de rendimiento con PowerShell

- **Tema:** rendimiento y pruebas.
- **Contexto:** el enunciado exige medir el endpoint más exigente: `POST`, con objetivo p95 ≤ 300 ms a 40 req/s.
- **Alternativas consideradas:** k6, curl con PowerShell y ApacheBench (`ab`).
- **Decisión:** script PowerShell con `Measure-Command` para realizar 40 solicitudes POST y documentar k6 como alternativa para pruebas de carga.
- **Justificación:** PowerShell está disponible en Windows y permite una comprobación rápida sin instalar dependencias adicionales.
- **Consecuencias:** la medición PowerShell es secuencial y no demuestra el comportamiento bajo 40 req/s concurrentes. k6 debe utilizarse para validar formalmente el objetivo de carga y calcular percentiles.
- **Dónde se ve:** sección “Benchmark de rendimiento” del `README.md`.

## Decisiones consolidadas y duplicadas

Durante el registro se documentaron dos veces algunos temas para dejar constancia de su importancia:

- **D-09 y D-12:** ambos describen el uso de SQL Server real en Docker para las pruebas de integración. Se mantienen como registros separados del historial, pero representan una misma decisión técnica.
- **D-07 y D-14:** ambos describen la paginación keyset por `Id` y el uso de `nextCursor`.
- **D-05 y D-15:** ambos documentan que el enmascaramiento se realiza en el servidor y que los DTOs no exponen los datos personales completos.

Si el documento se mantiene a futuro, estas entradas pueden consolidarse en una única decisión por tema, conservando el historial en control de versiones.

## Lo que quedó fuera y por qué

- **Revocatoria desde la pantalla de audiencia:** el enunciado indica que Protección de Datos registra la revocatoria desde otro sistema. Por eso no se implementó en esta pantalla.
- **Endpoint para crear campañas:** las campañas activas están definidas en el código (`BF-2026`, `NAV-2026`).
- **Endpoint para versiones de política:** la versión vigente está definida en el código (`PTD-2026-03`).
- **Autenticación real con JWT:** el enunciado permite una autenticación simulada.
- **Despliegue en la nube:** el enunciado indica que no se espera.
- **Internacionalización (i18n):** la interfaz está disponible únicamente en español.
- **Docker en producción:** Docker se utiliza para el entorno local de desarrollo y pruebas.
- **Pruebas end-to-end con Playwright:** se dejaron fuera por tiempo. Las pruebas de componentes y la auditoría axe cubren parte del alcance.
- **Migración de los 1,8 millones de contactos:** queda fuera del corte vertical.
- **Canal SMS:** está documentado en `GUIA-EXTENSION.md`, pero no está implementado.
- **Script de carga masiva (seed):** no se incluyó por restricciones de tiempo.

## Si hubiera más tiempo

1. Implementar `Idempotency-Key` en los encabezados para gestionar reintentos y respuestas ambiguas de red.
2. Incorporar Playwright para pruebas end-to-end completas.
3. Utilizar Testcontainers para levantar SQL Server automáticamente durante `dotnet test`.
4. Implementar autenticación real con un proveedor de identidad, JWT u OAuth 2.0/OIDC.
5. Crear el endpoint de revocatoria `POST /api/contactos/{id}/revocar`, con autorización y trazabilidad adecuadas.
6. Diseñar la migración de 1,8 millones de contactos mediante `SqlBulkCopy`.
7. Incorporar monitoreo con Application Insights o Seq para métricas y latencias p95.
8. Integrar pruebas de carga con k6 en CI.
9. Evaluar una caché distribuida como Redis para las consultas de audiencia.
10. Crear un endpoint de exportación CSV que aplique enmascaramiento y controles de autorización.
11. Implementar el canal SMS siguiendo `GUIA-EXTENSION.md`.
12. Crear un script de seed reproducible para generar o cargar 1,8 millones de contactos.

---

**Proyecto:** Brújula Mercadeo — Sistema de inscripción  
**Registro:** `DS-FS-20261218-yzji`  
**Última actualización documentada:** 20 de diciembre de 2026
