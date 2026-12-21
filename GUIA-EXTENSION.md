# Guía de extensión — Agregar canal SMS al corte

**Audiencia:** desarrollador junior con conocimiento de C# y React.  
**Objetivo:** agregar un tercer canal de autorización (`sms`) sin ayuda.

## 1. Contexto

El sistema soporta `correo` y `whatsapp`. Un canal `sms` permitiría contactar por mensaje de texto. Regla de negocio: **para autorizar SMS, el celular es obligatorio** (igual que WhatsApp).

## 2. Checklist

| Capa | Archivo | Cambio |
|---|---|---|
| Dominio | `Models/Autorizacion.cs` | Nada (el campo `Canal` es string libre) |
| BD | `BrujulaDbContext.cs` | Nada (no hay CHECK constraint sobre `Canal`) |
| Servicio | `Services/ContactoService.cs` | Agregar `"sms"` a `CanalesValidos` |
| Servicio | `Services/ContactoService.cs` | En `Validar()`, celular obligatorio si autoriza `sms` |
| API | `Controllers/ContactosController.cs` | Nada |
| Front | `types/api.ts` | Nada (los tipos son strings) |
| Front | `components/RegistrationForm.tsx` | Agregar checkbox "SMS" + estado `autorizaSms` |
| Front | `components/AudienceScreen.tsx` | Agregar `<option value="sms">SMS</option>` en filtro |
| Pruebas | `tests/Brujula.Api.Tests/ContactosTests.cs` | 2 tests nuevos: POST con SMS y GET filtrado |

## 3. Paso a paso

### 3.1 Backend: registrar el canal

Abre `src\Brujula.Api\Services\ContactoService.cs`. Busca:

```csharp
private static readonly string[] CanalesValidos = { "correo", "whatsapp" };
```

Cámbiala por:

```csharp
private static readonly string[] CanalesValidos = { "correo", "whatsapp", "sms" };
```

### 3.2 Backend: celular obligatorio para SMS

En el mismo archivo, en `Validar()`, busca:

```csharp
var autorizaWhats = req.Canales?.Any(c => c.Trim().ToLowerInvariant() == "whatsapp") == true;
if (autorizaWhats)
{
    if (string.IsNullOrWhiteSpace(req.Celular) || req.Celular.Length != 10 || !req.Celular.StartsWith("3") || !req.Celular.All(char.IsDigit))
        AddError(errores, "celular", "Celular obligatorio (10 dígitos, empieza por 3) si autoriza WhatsApp.");
}
```

Cámbialo por:

```csharp
var canalesQueRequierenCelular = new[] { "whatsapp", "sms" };
var requiereCelular = req.Canales?.Any(c => canalesQueRequierenCelular.Contains(c.Trim().ToLowerInvariant())) == true;
if (requiereCelular)
{
    if (string.IsNullOrWhiteSpace(req.Celular) || req.Celular.Length != 10 || !req.Celular.StartsWith("3") || !req.Celular.All(char.IsDigit))
        AddError(errores, "celular", "Celular obligatorio (10 dígitos, empieza por 3) si autoriza WhatsApp o SMS.");
}
```

### 3.3 Frontend: estado inicial

Abre `src\Brujula.Web\src\components\RegistrationForm.tsx`. **Nota: los checkboxes inician en `false` (Ley 1581, D-13).**

```tsx
const [form, setForm] = useState({
  nombre: '',
  correo: '',
  celular: '',
  ciudad: 'Bogotá',
  campana: 'BF-2026',
  autorizaCorreo: false,        // ← NO preseleccionado (Ley 1581)
  autorizaWhatsapp: false,
  autorizaSms: false,           // ← nuevo
});
```

### 3.4 Frontend: validación de celular

En `validar()`, cambia:

```tsx
if (form.autorizaWhatsapp || form.autorizaSms) {
  if (!/^3\d{9}$/.test(form.celular))
    e.celular = ['Celular obligatorio (10 dígitos, empieza por 3) si autoriza WhatsApp o SMS.'];
}
```

### 3.5 Frontend: agregar canal en submit

En `onSubmit`:

```tsx
const canales: string[] = [];
if (form.autorizaCorreo) canales.push('correo');
if (form.autorizaWhatsapp) canales.push('whatsapp');
if (form.autorizaSms) canales.push('sms');
```

### 3.6 Frontend: agregar checkbox

En el `<fieldset>` de canales:

```tsx
<label>
  <input
    type="checkbox"
    checked={form.autorizaSms}
    onChange={(e) => setForm({ ...form, autorizaSms: e.target.checked })}
  />
  SMS
</label>
```

### 3.7 Frontend: filtro de audiencia

Abre `src\Brujula.Web\src\components\AudienceScreen.tsx`. Busca:

```tsx
<select id="f-canal" value={canal} onChange={(e) => setCanal(e.target.value)}>
  <option value="">Todos</option>
  <option value="correo">Correo</option>
  <option value="whatsapp">WhatsApp</option>
</select>
```

Agrega:

```tsx
  <option value="sms">SMS</option>
```

### 3.8 Backend: agregar pruebas

Abre `tests\Brujula.Api.Tests\ContactosTests.cs`. Agrega:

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
    Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
}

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
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
    var resp = await client.GetAsync("/api/contactos?canal=sms");
    Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

    var json = await resp.Content.ReadAsStringAsync();
    Assert.Contains("con.sms", json);
    Assert.DoesNotContain("sin.sms", json);
}
```

### 3.9 Verificar

```powershell
cd C:\Dev\brujula-inscripcion
.\test-all.ps1
```

Resultado esperado: **13 backend** (11+2) + **6 frontend** = 19 passing.

### 3.10 Probar manualmente

1. `.\run-api.ps1` en una terminal.
2. `cd src\Brujula.Web; npm run dev` en otra.
3. En `http://localhost:5173/`:
   - Llena el formulario, marca **SMS**, deja celular vacío → error.
   - Ahora pon `3001234567` → 201.
4. En `http://localhost:5173/audiencia`:
   - Token: `demo-token-2026`.
   - Filtra por canal `SMS` → aparece el contacto.

### 3.11 Commit

```powershell
git add .
git commit -m "feat: add SMS channel support"
```

## 4. Qué NO cambiar

- **NO** agregues `CHECK constraint` sobre `Canal`. Es string libre para extensibilidad.
- **NO** cambies `Enmascarador`. El correo y celular se enmascaran igual.
- **NO** dupliques validación en el controlador. Está en `ContactoService.Validar`.
- **NO** añadas campo nuevo a `Contacto`. El canal pertenece a `Autorizacion`.
- **NO** preselecciones `autorizaSms: true`. La Ley 1581 exige consentimiento expreso.

## 5. FAQ

**¿Por qué no hay `enum` para el canal?**  
Porque agregar un valor al enum requiere migración + recompilación. Con string, el cambio es solo en la lista `CanalesValidos`.

**¿Y si en el futuro hay 10 canales?**  
Migrar a `enum` o tabla `Canal`. Para 3, lista estática es más simple.

**¿Dónde se prueba la revocatoria de SMS?**  
La registra Protección de Datos desde otro sistema. Endpoint futuro: `POST /api/contactos/{id}/revocar` con body `{ canal: "sms" }`.

**¿Cómo se relaciona con la ventana de idempotencia?**  
En el código actual, `CrearAsync` no usa ventana de tiempo fija. Usa "ya existe otorga en esta campaña para este canal". Así, si un usuario re-autoriza tras revocar, se agrega una nueva autorización legítimamente.

---

**Proyecto:** Brújula Mercadeo  
**Documento:** Guía de extensión SMS  
**Versión:** 1.0
