import axios from "axios";
import type {
  CrearContactoRequest,
  ContactoResponse,
  ContactoAudiencia,
  PaginacionResponse,
} from "../../types/api";

const api = axios.create({
  baseURL: "/api",
  timeout: 10000, // 10 segundos (NO 5s como el sistema viejo)
});

export async function crearContacto(
  req: CrearContactoRequest,
): Promise<ContactoResponse> {
  const { data } = await api.post<ContactoResponse>("/contactos", req);
  return data;
}

export async function listarAudiencia(params: {
  ciudad?: string;
  canal?: string;
  correo?: string;
  cursor?: number | null;
  pageSize?: number;
  token: string;
}): Promise<PaginacionResponse<ContactoAudiencia>> {
  const { token, ...query } = params;
  const { data } = await api.get<PaginacionResponse<ContactoAudiencia>>(
    "/contactos",
    {
      params: query,
      headers: { Authorization: `Bearer ${token}` },
    },
  );
  return data;
}
