import { useEffect, useState } from 'react';
import { listarAudiencia } from '../api/client';
import type { ContactoAudiencia } from '../types/api';
import './AudienceScreen.css';

const CIUDADES = ['', 'Bogotá', 'Medellín', 'Cali', 'Barranquilla', 'Bucaramanga', 'Otra'];

export default function AudienceScreen() {
  const [token, setToken] = useState<string>(() => sessionStorage.getItem('token') ?? '');
  const [inputToken, setInputToken] = useState('');
  const [ciudad, setCiudad] = useState('');
  const [canal, setCanal] = useState('');
  const [correo, setCorreo] = useState('');
  const [items, setItems] = useState<ContactoAudiencia[]>([]);
  const [cursor, setCursor] = useState<number | null>(null);
  const [hasMore, setHasMore] = useState(false);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function cargar(desdeCursor: number | null = null) {
    if (!token) return;
    setCargando(true);
    setError(null);
    try {
      const res = await listarAudiencia({
        ciudad: ciudad || undefined,
        canal: canal || undefined,
        correo: correo || undefined,
        cursor: desdeCursor,
        token,
      });
      setItems(desdeCursor ? [...items, ...res.items] : res.items);
      setCursor(res.nextCursor);
      setHasMore(res.hasMore);
    } catch (e: unknown) {
      const anyE = e as { response?: { status?: number; data?: { detail?: string } } };
      if (anyE.response?.status === 401) setError('Token inválido.');
      else setError(anyE.response?.data?.detail ?? 'Error al cargar.');
    } finally {
      setCargando(false);
    }
  }

  useEffect(() => {
    if (!token) return;

    const timeoutId = window.setTimeout(() => {
      void cargar(null);
    }, 0);

    return () => window.clearTimeout(timeoutId);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [token]);

  if (!token) {
    return (
      <main className="audience-login">
        <h1>Acceso de analista</h1>
        <label htmlFor="token">Token de analista</label>
        <input
          id="token"
          type="password"
          value={inputToken}
          onChange={(e) => setInputToken(e.target.value)}
        />
        <button
          className="audience-login__btn"
          onClick={() => {
            if (!inputToken) return;
            sessionStorage.setItem('token', inputToken);
            setToken(inputToken);
          }}
        >
          Entrar
        </button>
      </main>
    );
  }

  return (
    <main className="audience-page">
      <header className="audience-page__header">
        <h1>Audiencia</h1>
        <button
          className="btn"
          onClick={() => {
            sessionStorage.removeItem('token');
            setToken('');
            setItems([]);
          }}
        >
          Salir
        </button>
      </header>

      <div className="audience-filters">
        <div>
          <label htmlFor="f-ciudad">Ciudad</label>
          <select id="f-ciudad" value={ciudad} onChange={(e) => setCiudad(e.target.value)}>
            <option value="">Todas</option>
            {CIUDADES.filter(Boolean).map((c) => (
              <option key={c} value={c}>{c}</option>
            ))}
          </select>
        </div>
        <div>
          <label htmlFor="f-canal">Canal</label>
          <select id="f-canal" value={canal} onChange={(e) => setCanal(e.target.value)}>
            <option value="">Todos</option>
            <option value="correo">Correo</option>
            <option value="whatsapp">WhatsApp</option>
          </select>
        </div>
        <div>
          <label htmlFor="f-correo">Buscar por correo</label>
          <input
            id="f-correo"
            type="email"
            value={correo}
            onChange={(e) => setCorreo(e.target.value)}
            placeholder="persona@correo.com"
          />
        </div>
        <div>
          <button className="btn btn--primary" onClick={() => cargar(null)} disabled={cargando}>
            {cargando ? 'Cargando...' : 'Buscar'}
          </button>
        </div>
      </div>

      {error && (
        <div role="alert" className="alert alert--error">
          {error}
        </div>
      )}

      <div className="audience-table-wrap">
        <table className="audience-table">
          <thead>
            <tr>
              <th>Nombre</th>
              <th>Ciudad</th>
              <th>Correo</th>
              <th>Celular</th>
              <th>Canales vigentes</th>
              <th>Última autorización</th>
            </tr>
          </thead>
          <tbody>
            {items.map((c) => (
              <tr key={c.id}>
                <td>{c.nombre}</td>
                <td>{c.ciudad}</td>
                <td>{c.correoEnmascarado}</td>
                <td>{c.celularEnmascarado ?? '—'}</td>
                <td>
                  {c.canalesVigentes.length > 0
                    ? c.canalesVigentes.map((can) => (
                        <span key={can} className="badge">{can}</span>
                      ))
                    : '—'}
                </td>
                <td>
                  {new Date(
                    /Z$|[+-]\d{2}:?\d{2}$/.test(c.ultimaAutorizacionUtc)
                      ? c.ultimaAutorizacionUtc
                      : c.ultimaAutorizacionUtc + 'Z'
                  ).toLocaleString('es-CO', {
                    timeZone: 'America/Bogota',
                  })}
                </td>
              </tr>
            ))}
            {items.length === 0 && !cargando && (
              <tr>
                <td colSpan={6} className="empty-row">
                  Sin resultados
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>

      {hasMore && (
        <div className="pagination">
          <button className="btn" onClick={() => cargar(cursor)} disabled={cargando}>
            Cargar más
          </button>
        </div>
      )}
    </main>
  );
}