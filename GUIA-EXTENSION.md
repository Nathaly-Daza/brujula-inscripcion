# Guía de extensión — Agregar canal SMS al sistema

**Proyecto:** Brújula Mercadeo  
**Identificador:** DS-FS-20261218-yzji  
**Audiencia:** Desarrollador junior con conocimientos de C# y React.  
**Objetivo:** Incorporar un tercer canal de autorización (`sms`) al sistema, sin necesidad de asistencia adicional.

---

## 1. Contexto

Actualmente, el sistema soporta dos canales de autorización:

- `correo`
- `whatsapp`

La incorporación del canal `sms` permitirá que los usuarios autoricen el envío de comunicaciones mediante mensajes de texto.

La regla de negocio será la misma que se utiliza para WhatsApp:

**Para autorizar comunicaciones mediante SMS, el número de celular es obligatorio.**

El objetivo es extender la funcionalidad existente sin modificar innecesariamente la arquitectura, el modelo de datos o las reglas actuales del sistema.

---

## 2. Checklist de cambios

Antes de comenzar, identifica las capas y archivos que intervienen en la implementación.

| Capa | Archivo | Cambio requerido |
|---|---|---|
| Dominio | `Models/Autorizacion.cs` | Ninguno. El campo `Canal` es de tipo string y permite nuevos valores. |
| Base de datos | `BrujulaDbContext.cs` | Ninguno. No existe una restricción CHECK sobre `Canal`. |
| Servicio | `Services/ContactoService.cs` | Agregar `"sms"` a `CanalesValidos`. |
| Servicio | `Services/ContactoService.cs` | Actualizar `Validar()` para exigir celular cuando se autorice SMS. |
| API | `Controllers/ContactosController.cs` | Ninguno. El controlador utiliza el servicio existente. |
| Frontend | `types/api.ts` | Ninguno. Los tipos de canal se manejan como strings. |
| Frontend | `components/RegistrationForm.tsx` | Agregar checkbox SMS y estado `autorizaSms`. |
| Frontend | `components/AudienceScreen.tsx` | Agregar opción SMS al filtro de canales. |
| Pruebas | `tests/Brujula.Api.Tests/ContactosTests.cs` | Incorporar dos pruebas: POST con SMS y GET filtrado por SMS. |

---

## 3. Implementación paso a paso

### 3.1. Backend: registrar SMS como canal válido

**Archivo:**

```text
src/Brujula.Api/Services/ContactoService.cs
```

Busca la declaración actual:

```csharp
private static readonly string[] CanalesValidos = { "correo", "whatsapp" };
```

Reemplázala por:

```csharp
private static readonly string[] CanalesValidos =
{
    "correo",
    "whatsapp",
    "sms"
};
```

Con este cambio, el servicio reconocerá `sms` como un canal válido de autorización.

### 3.2. Backend: exigir celular para SMS

En el mismo archivo, localiza el método `Validar()` y busca el bloque que actualmente comprueba si el usuario autoriza WhatsApp:

```csharp
var autorizaWhats = req.Canales?.Any(c =>
    c.Trim().ToLowerInvariant() == "whatsapp") == true;

if (autorizaWhats)
{
    if (string.IsNullOrWhiteSpace(req.Celular) ||
        req.Celular.Length != 10 ||
        !req.Celular.StartsWith("3") ||
        !req.Celular.All(char.IsDigit))
    {
        AddError(
            errores,
            "celular",
            "Celular obligatorio (10 dígitos, empieza por 3) si autoriza WhatsApp."
        );
    }
}
```

Reemplázalo por:

```csharp
var canalesQueRequierenCelular = new[] { "whatsapp", "sms" };

var requiereCelular = req.Canales?.Any(c =>
    canalesQueRequierenCelular.Contains(
        c.Trim().ToLowerInvariant()
    )
) == true;

if (requiereCelular)
{
    if (string.IsNullOrWhiteSpace(req.Celular) ||
        req.Celular.Length != 10 ||
        !req.Celular.StartsWith("3") ||
        !req.Celular.All(char.IsDigit))
    {
        AddError(
            errores,
            "celular",
            "Celular obligatorio (10 dígitos, empieza por 3) si autoriza WhatsApp o SMS."
        );
    }
}
```

**Resultado esperado:**

- Si el usuario autoriza únicamente correo, el celular no es obligatorio.
- Si autoriza WhatsApp, el celular es obligatorio.
- Si autoriza SMS, el celular es obligatorio.
- Si autoriza WhatsApp y SMS, el celular sigue siendo obligatorio.

La validación permanece centralizada en `ContactoService.Validar()`, evitando duplicar reglas de negocio en el controlador.

### 3.3. Frontend: agregar el checkbox SMS

**Archivo:**

```text
src/Brujula.Web/src/components/RegistrationForm.tsx
```

**Paso 1. Actualizar el estado inicial**

Busca el estado del formulario:

```tsx
const [form, setForm] = useState({
  nombre: '',
  correo: '',
  celular: '',
  ciudad: 'Bogotá',
  campana: 'BF-2026',
  autorizaCorreo: true,
  autorizaWhatsapp: false,
});
```

Agrega `autorizaSms: false`:

```tsx
const [form, setForm] = useState({
  nombre: '',
  correo: '',
  celular: '',
  ciudad: 'Bogotá',
  campana: 'BF-2026',
  autorizaCorreo: true,
  autorizaWhatsapp: false,
  autorizaSms: false,
});
```

**Paso 2. Actualizar la validación del celular**

Dentro de `validar()`, localiza la condición que exige el celular para WhatsApp.

Reemplázala por:

```tsx
if (form.autorizaWhatsapp || form.autorizaSms) {
  if (!/^3\d{9}$/.test(form.celular)) {
    e.celular = [
      'Celular obligatorio (10 dígitos, empieza por 3) si autoriza WhatsApp o SMS.'
    ];
  }
}
```

Esta expresión regular valida que el número:

- Comience por el dígito `3`.
- Contenga exactamente 10 dígitos.
- No incluya letras ni caracteres especiales.

**Paso 3. Agregar SMS a la lista de canales**

Dentro de `onSubmit`, localiza la construcción del arreglo de canales:

```tsx
const canales: string[] = [];

if (form.autorizaCorreo) canales.push('correo');
if (form.autorizaWhatsapp) canales.push('whatsapp');
```

Actualízalo:

```tsx
const canales: string[] = [];

if (form.autorizaCorreo) canales.push('correo');
if (form.autorizaWhatsapp) canales.push('whatsapp');
if (form.autorizaSms) canales.push('sms');
```

**Paso 4. Agregar el checkbox al formulario**

Dentro del `<fieldset>` donde se encuentran los demás canales de autorización, agrega:

```tsx
<label style={{ display: 'block' }}>
  <input
    type="checkbox"
    checked={form.autorizaSms}
    onChange={(e) =>
      setForm({
        ...form,
        autorizaSms: e.target.checked
      })
    }
  />
  SMS
</label>
```

Con esto, el usuario podrá seleccionar SMS como un canal adicional de autorización.

### 3.4. Frontend: agregar SMS al filtro de audiencia

**Archivo:**

```text
src/Brujula.Web/src/components/AudienceScreen.tsx
```

Busca el selector de canales:

```tsx
<select
  id="f-canal"
  value={canal}
  onChange={(e) => setCanal(e.target.value)}
>
  <option value="">Todos</option>
  <option value="correo">Correo</option>
  <option value="whatsapp">WhatsApp</option>
</select>
```

Agrega la opción SMS:

```tsx
<select
  id="f-canal"
  value={canal}
  onChange={(e) => setCanal(e.target.value)}
>
  <option value="">Todos</option>
  <option value="correo">Correo</option>
  <option value="whatsapp">WhatsApp</option>
  <option value="sms">SMS</option>
</select>
```

Esto permitirá filtrar los contactos que tengan una autorización vigente para recibir comunicaciones mediante SMS.

### 3.5. Backend: agregar pruebas automatizadas

**Archivo:**

```text
tests/Brujula.Api.Tests/ContactosTests.cs
```

Se deben incorporar dos pruebas para verificar tanto la validación del celular como el funcionamiento del filtro de audiencia.

**Prueba 1: SMS sin celular debe devolver HTTP 400**

```csharp
[Fact]
public async Task POST_SmsSinCelular_Devuelve400()
{
    var body = new
    {
        nombre = "SMS Sin Celular",
        correo = "smssincel@correo.com",
        ciudad = "Cali",
        campana = "BF-2026",
        versionPolitica = "PTD-2026-03",
        canales = new[] { "sms" }
    };

    var resp = await PostAsync(body);

    Assert.Equal(
        HttpStatusCode.BadRequest,
        resp.StatusCode
    );
}
```

**Resultado esperado:** el servidor debe rechazar la solicitud porque el usuario seleccionó SMS, pero no proporcionó un número de celular válido.

**Prueba 2: filtro GET por SMS**

```csharp
[Fact]
public async Task GET_FiltroSms_DevuelveSoloContactosConSmsVigente()
{
    var bodyConSms = new
    {
        nombre = "Con SMS",
        correo = "con.sms@correo.com",
        celular = "3001234567",
        ciudad = "Bogotá",
        campana = "BF-2026",
        versionPolitica = "PTD-2026-03",
        canales = new[] { "sms" }
    };

    var bodySinSms = BodyValido("sin.sms@correo.com");

    await PostAsync(bodyConSms);
    await PostAsync(bodySinSms);

    var client = Client();

    client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", Token);

    var resp = await client.GetAsync("/api/contactos?canal=sms");

    Assert.Equal(
        HttpStatusCode.OK,
        resp.StatusCode
    );

    var json = await resp.Content.ReadAsStringAsync();

    Assert.Contains("con.sms", json);
    Assert.DoesNotContain("sin.sms", json);
}
```

**Resultado esperado:**

- El endpoint debe responder HTTP 200.
- El contacto con autorización SMS debe aparecer en el resultado.
- El contacto sin autorización SMS no debe aparecer.

La prueba presupone que los datos de prueba están aislados y que el endpoint devuelve los contactos con autorizaciones vigentes.

### 3.6. Ejecutar las pruebas

Una vez realizados los cambios, abre PowerShell y ejecuta:

**Paso 1. Ejecutar pruebas del backend**

```powershell
cd C:\Dev\brujula-inscripcion

dotnet test
```

**Paso 2. Ejecutar pruebas del frontend**

```powershell
cd src\Brujula.Web

npm test
```

**Resultado esperado:**

| Suite | Cantidad esperada |
|---|---:|
| Pruebas backend | 10 |
| Pruebas frontend | 3 |
| Total | 13 |

Todas las pruebas deben finalizar correctamente.

### 3.7. Prueba manual de funcionamiento

Después de superar las pruebas automatizadas, realiza una validación manual.

**Paso 1. Iniciar el backend**

Desde el proyecto de API:

```powershell
dotnet run --urls http://localhost:5000
```

**Paso 2. Iniciar el frontend**

Desde el proyecto web:

```powershell
npm run dev
```

**Paso 3. Abrir el formulario**

Ingresa a:

```text
http://localhost:5173/
```

Realiza las siguientes comprobaciones:

1. Completa el formulario.
2. Marca la opción SMS.
3. Deja vacío el campo celular.
4. Intenta enviar el formulario.

**Resultado esperado:** debe aparecer un mensaje de validación indicando que el celular es obligatorio.

**Paso 4. Probar con un celular válido**

Ingresa:

```text
3001234567
```

Intenta enviar nuevamente el formulario.

**Resultado esperado:** la solicitud debe procesarse correctamente y el contacto debe quedar registrado con autorización SMS.

**Paso 5. Verificar el filtro de audiencia**

Ingresa a:

```text
http://localhost:5173/audiencia
```

Utiliza el token de demostración:

```text
demo-token-2026
```

Selecciona el filtro de canal SMS.

**Resultado esperado:** debe aparecer el contacto creado con autorización SMS.

### 3.8. Crear el commit

Cuando todas las pruebas hayan finalizado correctamente y se haya validado el funcionamiento manual, registra los cambios en Git.

```powershell
git add .

git commit -m "feat: add SMS channel support"
```

El commit permitirá identificar claramente la incorporación del nuevo canal dentro del historial del proyecto.

---

## 4. Qué NO cambiar

Para conservar la arquitectura actual y evitar introducir modificaciones innecesarias, se deben respetar las siguientes restricciones:

### 4.1. No agregar restricciones CHECK sobre Canal

No agregues una restricción `CHECK` sobre la columna `Canal`.

La columna utiliza un tipo `string` libre intencionalmente para facilitar la incorporación de nuevos canales sin necesidad de modificar el esquema de la base de datos.

### 4.2. No modificar Enmascarador

No es necesario modificar la clase `Enmascarador`.

El correo electrónico y el celular deben continuar enmascarándose de la misma manera, independientemente del canal de autorización seleccionado.

### 4.3. No duplicar la validación en el controlador

No agregues validaciones de negocio directamente en `ContactosController`.

La lógica de validación debe permanecer centralizada en:

```text
ContactoService.Validar()
```

Esto permite mantener una única fuente de reglas de negocio y facilita su mantenimiento.

### 4.4. No agregar campos nuevos a Contacto

No agregues un campo adicional a la entidad `Contacto` para identificar el canal.

El canal de comunicación pertenece a la entidad `Autorizacion`, no al contacto.

Un mismo contacto puede tener diferentes autorizaciones para distintos canales.

---

## 5. Criterios de aceptación

La extensión SMS se considera implementada cuando se cumplen las siguientes condiciones:

- [ ] `sms` está incluido en `CanalesValidos`.
- [ ] El backend exige un celular válido cuando se autoriza SMS.
- [ ] El frontend muestra el checkbox SMS.
- [ ] El estado `autorizaSms` se actualiza correctamente.
- [ ] El formulario envía `sms` dentro del arreglo de canales.
- [ ] El filtro de audiencia permite seleccionar SMS.
- [ ] El POST sin celular devuelve HTTP 400.
- [ ] El GET filtrado por SMS devuelve únicamente contactos con autorización SMS vigente.
- [ ] Todas las pruebas automatizadas pasan.
- [ ] La prueba manual de registro y filtrado funciona correctamente.
- [ ] Los cambios quedan registrados en Git.

---

## 6. Resultado esperado

Al finalizar esta extensión, el sistema Brújula Mercadeo contará con tres canales de autorización:

| Canal | Celular obligatorio | Estado |
|---|---|---|
| Correo | No | Soportado |
| WhatsApp | Sí | Soportado |
| SMS | Sí | Nuevo canal incorporado |

La implementación reutiliza la arquitectura y las reglas de negocio existentes, evitando cambios innecesarios en la base de datos y manteniendo la separación de responsabilidades entre backend, frontend y dominio.

**Principio de diseño:** agregar nuevos canales debe ser una extensión de la funcionalidad existente, no una modificación estructural de todo el sistema.

---

**Proyecto:** Brújula Mercadeo  
**Identificador:** DS-FS-20261218-yzji  
**Documento:** Guía de extensión  
**Versión:** 1.0  
**Estado:** Guía de implementación