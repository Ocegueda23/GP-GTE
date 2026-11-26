import { enviar, obtener } from "./http";

/* ---------- Tarifas por nivel ---------- */

export interface TarifaNivel {
  idTarifaNivel: number;
  idNivel: number;
  nivel: string;
  costoHora: number;
  vigenciaDesde: string;
}

export async function obtenerTarifas() {
  return obtener<TarifaNivel[]>("/api/v1/costeo/tarifas");
}

export async function crearTarifa(datos: { idNivel: number; costoHora: number; vigenciaDesde: string }) {
  return enviar<TarifaNivel>("post", "/api/v1/costeo/tarifas", datos);
}

export async function actualizarTarifa(
  idTarifaNivel: number, datos: { costoHora: number; vigenciaDesde: string },
) {
  return enviar<TarifaNivel>("put", `/api/v1/costeo/tarifas/${idTarifaNivel}`, datos);
}

export async function retirarTarifa(idTarifaNivel: number) {
  return enviar<object>("put", `/api/v1/costeo/tarifas/${idTarifaNivel}/retirar`, {});
}

/* ---------- Presupuesto por proyecto ---------- */

export interface PresupuestoProyecto {
  idPresupuestoProyecto: number;
  idProyecto: number;
  proyecto: string;
  anio: number;
  montoAutorizado: number;
  horasAutorizadas: number;
}

export async function obtenerPresupuestos(idProyecto: number) {
  const params = new URLSearchParams();
  params.set("idProyecto", String(idProyecto));
  return obtener<PresupuestoProyecto[]>("/api/v1/costeo/presupuestos", params);
}

export async function crearPresupuesto(datos: {
  idProyecto: number; anio: number; montoAutorizado: number; horasAutorizadas: number;
}) {
  return enviar<PresupuestoProyecto>("post", "/api/v1/costeo/presupuestos", datos);
}

export async function actualizarPresupuesto(
  idPresupuestoProyecto: number, datos: { montoAutorizado: number; horasAutorizadas: number },
) {
  return enviar<PresupuestoProyecto>("put", `/api/v1/costeo/presupuestos/${idPresupuestoProyecto}`, datos);
}

export async function retirarPresupuesto(idPresupuestoProyecto: number) {
  return enviar<object>("put", `/api/v1/costeo/presupuestos/${idPresupuestoProyecto}/retirar`, {});
}

/* ---------- Reporte de costo real ---------- */

export interface CostoUsuario {
  idUsuario: number;
  usuario: string;
  minutos: number;
  horas: number;
  costo: number;
}

export interface CostoProyecto {
  idProyecto: number;
  proyecto: string;
  anio: number;
  montoAutorizado: number;
  horasAutorizadas: number;
  horasReales: number;
  costoReal: number;
  detallePorUsuario: CostoUsuario[];
}

/* ---------- Consulta de costo por dimension ---------- */

export type AgruparCosto = "proyecto" | "sprint" | "release" | "ingeniero";

export interface CostoConsultaFila {
  id: number | null;
  /** Folio del sprint o del release; solo viene al agrupar por esas dos dimensiones. */
  folio: string | null;
  nombre: string;
  horas: number;
  costo: number;
  items: number;
  porcentajeDelCosto: number;
  minutosSinTarifa: number;
}

export interface CostoConsulta {
  desde: string;
  hasta: string;
  agruparPor: AgruparCosto;
  horas: number;
  costo: number;
  minutosSinTarifa: number;
  filas: CostoConsultaFila[];
}

export interface FiltroCostoConsulta {
  agruparPor: AgruparCosto;
  desde: string;
  hasta: string;
  idProyecto?: number | null;
  idSprint?: number | null;
  idRelease?: number | null;
  idUsuario?: number | null;
}

export async function obtenerCostoConsulta(filtro: FiltroCostoConsulta) {
  const params = new URLSearchParams();
  for (const [clave, valor] of Object.entries(filtro)) {
    if (valor !== null && valor !== undefined && valor !== "") params.set(clave, String(valor));
  }
  return obtener<CostoConsulta>("/api/v1/costeo/consulta", params);
}

export async function obtenerCostoProyecto(idProyecto: number, anio: number) {
  const params = new URLSearchParams();
  params.set("anio", String(anio));
  return obtener<CostoProyecto>(`/api/v1/costeo/proyectos/${idProyecto}`, params);
}
