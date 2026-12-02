import { enviar, obtener } from "./http";

export interface Notificacion {
  idNotificacion: number;
  titulo: string;
  mensaje: string | null;
  entidad: string | null;
  idEntidad: number | null;
  url: string | null;
  leida: boolean;
  fechaLeida: string | null;
  fechaRegistro: string;
}

export interface NotificacionesPagina {
  total: number;
  pagina: number;
  tamano: number;
  items: Notificacion[];
}

/** La campana pide solo las ultimas 5; la pantalla de notificaciones pagina el resto. */
export async function obtenerNotificaciones(soloNoLeidas: boolean, pagina = 1, tamano = 5) {
  return obtener<NotificacionesPagina>("/api/v1/me/notificaciones", new URLSearchParams({
    soloNoLeidas: String(soloNoLeidas),
    pagina: String(pagina),
    tamano: String(tamano),
  }));
}

export async function marcarNotificacionLeida(idNotificacion: number) {
  const { mensaje } = await enviar<object>("put", `/api/v1/me/notificaciones/${idNotificacion}/leer`);
  return mensaje;
}

export async function marcarTodasNotificacionesLeidas() {
  const { mensaje } = await enviar<object>("put", "/api/v1/me/notificaciones/leer-todas");
  return mensaje;
}
