export interface CrearContactoRequest {
  nombre: string;
  correo: string;
  celular?: string;
  ciudad: string;
  campana: string;
  versionPolitica: string;
  canales: string[];
}

export interface ContactoResponse {
  id: number;
  mensaje: string;
}

export interface ContactoAudiencia {
  id: number;
  nombre: string;
  ciudad: string;
  correoEnmascarado: string;
  celularEnmascarado: string | null;
  canalesVigentes: string[];
  ultimaAutorizacionUtc: string;
}

export interface PaginacionResponse<T> {
  items: T[];
  pageSize: number;
  nextCursor: number | null;
  hasMore: boolean;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
}