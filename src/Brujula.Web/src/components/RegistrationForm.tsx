import { useState } from "react";
import type { FormEvent, ReactNode } from "react";
import axios from "axios";
import { crearContacto } from "../api/client";
import type { CrearContactoRequest, ProblemDetails } from "../types/api";
import "./RegistrationForm.css";

const CIUDADES = [
  "Bogotá",
  "Medellín",
  "Cali",
  "Barranquilla",
  "Bucaramanga",
  "Otra",
];
const CAMPANAS = ["BF-2026", "NAV-2026"];
const VERSION_POLITICA = "PTD-2026-03";

export default function RegistrationForm() {
  const [form, setForm] = useState({
    nombre: "",
    correo: "",
    celular: "",
    ciudad: "Bogotá",
    campana: "BF-2026",
    autorizaCorreo: false,
    autorizaWhatsapp: false,
  });
  const [errores, setErrores] = useState<Record<string, string[]>>({});
  const [enviando, setEnviando] = useState(false);
  const [exito, setExito] = useState<string | null>(null);

  function validar(): Record<string, string[]> {
    const e: Record<string, string[]> = {};
    if (form.nombre.trim().length < 2 || form.nombre.trim().length > 80)
      e.nombre = ["Debe tener entre 2 y 80 caracteres."];
    if (!form.correo.includes("@") || form.correo.length > 254)
      e.correo = ["Correo inválido."];
    if (form.autorizaWhatsapp) {
      if (!/^3\d{9}$/.test(form.celular))
        e.celular = [
          "Celular obligatorio (10 dígitos, empieza por 3) si autoriza WhatsApp.",
        ];
    } else if (form.celular && !/^3\d{9}$/.test(form.celular)) {
      e.celular = ["Celular inválido (10 dígitos, empieza por 3)."];
    }
    if (!form.autorizaCorreo && !form.autorizaWhatsapp)
      e.canales = ["Debe autorizar al menos un canal."];
    return e;
  }

  async function onSubmit(ev: FormEvent) {
    ev.preventDefault();
    setExito(null);
    const validacion = validar();
    if (Object.keys(validacion).length > 0) {
      setErrores(validacion);
      return;
    }
    setErrores({});
    setEnviando(true);
    const canales: string[] = [];
    if (form.autorizaCorreo) canales.push("correo");
    if (form.autorizaWhatsapp) canales.push("whatsapp");
    const req: CrearContactoRequest = {
      nombre: form.nombre.trim(),
      correo: form.correo.trim(),
      celular: form.celular.trim() || undefined,
      ciudad: form.ciudad,
      campana: form.campana,
      versionPolitica: VERSION_POLITICA,
      canales,
    };
    try {
      const r = await crearContacto(req);
      setExito(r.mensaje);
    } catch (err: unknown) {
      const pd: ProblemDetails | undefined = axios.isAxiosError<ProblemDetails>(
        err,
      )
        ? err.response?.data
        : undefined;
      if (pd?.errors) setErrores(pd.errors);
      else
        setErrores({
          general: [pd?.detail ?? "Error al enviar. Intenta de nuevo."],
        });
    } finally {
      setEnviando(false);
    }
  }

  return (
    <main className="form-page">
      <h1 className="form-page__title">Inscripción a la campaña</h1>
      <p className="form-page__subtitle">
        Autoriza recibir ofertas por correo o WhatsApp. Puedes revocar tu
        autorización llamando a la línea de servicio.
      </p>

      {exito && (
        <div role="status" aria-live="polite" className="alert alert--success">
          {exito}
        </div>
      )}
      {errores.general && (
        <div role="alert" className="alert alert--error">
          {errores.general.join(" ")}
        </div>
      )}

      <form onSubmit={onSubmit} noValidate>
        <Campo label="Nombre completo" id="nombre" error={errores.nombre?.[0]}>
          <input
            id="nombre"
            type="text"
            className="form-field__input"
            value={form.nombre}
            onChange={(e) => setForm({ ...form, nombre: e.target.value })}
            required
            autoComplete="name"
            aria-invalid={!!errores.nombre}
            aria-describedby={errores.nombre ? "nombre-error" : undefined}
          />
        </Campo>

        <Campo
          label="Correo electrónico"
          id="correo"
          error={errores.correo?.[0]}
        >
          <input
            id="correo"
            type="email"
            className="form-field__input"
            value={form.correo}
            onChange={(e) => setForm({ ...form, correo: e.target.value })}
            required
            autoComplete="email"
            aria-invalid={!!errores.correo}
            aria-describedby={errores.correo ? "correo-error" : undefined}
          />
        </Campo>

        <Campo
          label="Celular (opcional)"
          id="celular"
          error={errores.celular?.[0]}
        >
          <input
            id="celular"
            type="tel"
            inputMode="numeric"
            maxLength={10}
            className="form-field__input"
            value={form.celular}
            onChange={(e) => setForm({ ...form, celular: e.target.value })}
            autoComplete="tel-national"
            aria-invalid={!!errores.celular}
            aria-describedby={errores.celular ? "celular-error" : undefined}
          />
        </Campo>

        <Campo label="Ciudad" id="ciudad">
          <select
            id="ciudad"
            className="form-field__input"
            value={form.ciudad}
            onChange={(e) => setForm({ ...form, ciudad: e.target.value })}
          >
            {CIUDADES.map((c) => (
              <option key={c} value={c}>
                {c}
              </option>
            ))}
          </select>
        </Campo>

        <Campo label="Campaña" id="campana">
          <select
            id="campana"
            className="form-field__input"
            value={form.campana}
            onChange={(e) => setForm({ ...form, campana: e.target.value })}
          >
            {CAMPANAS.map((c) => (
              <option key={c} value={c}>
                {c}
              </option>
            ))}
          </select>
        </Campo>

        <fieldset className="form-channels">
          <legend>Canales autorizados</legend>
          <label>
            <input
              type="checkbox"
              checked={form.autorizaCorreo}
              onChange={(e) =>
                setForm({ ...form, autorizaCorreo: e.target.checked })
              }
            />
            Correo electrónico
          </label>
          <label>
            <input
              type="checkbox"
              checked={form.autorizaWhatsapp}
              onChange={(e) =>
                setForm({ ...form, autorizaWhatsapp: e.target.checked })
              }
            />
            WhatsApp
          </label>
          {errores.canales && (
            <p id="canales-error" role="alert" className="form-field__error">
              {errores.canales[0]}
            </p>
          )}
        </fieldset>

        <p className="form-legal">
          Al enviar aceptas la política de tratamiento de datos{" "}
          <strong>{VERSION_POLITICA}</strong>.
        </p>

        <button type="submit" disabled={enviando} className="form-submit">
          {enviando ? "Enviando..." : "Inscribirme"}
        </button>
      </form>
    </main>
  );
}

function Campo({
  label,
  id,
  error,
  children,
}: {
  label: string;
  id: string;
  error?: string;
  children: ReactNode;
}) {
  return (
    <div className="form-field">
      <label htmlFor={id} className="form-field__label">
        {label}
      </label>
      {children}
      {error && (
        <p id={`${id}-error`} role="alert" className="form-field__error">
          {error}
        </p>
      )}
    </div>
  );
}
