import { http, lanzarErrorApi, ErrorApi, type ApiResponse } from "./http";

export interface FilaCargaValidacion {
  numeroFila: number;
  proyecto: string | null;
  tipo: string | null;
  titulo: string | null;
  asignado: string | null;
  estatus: string | null;
  fechaInicio: string | null;
  fechaFin: string | null;
  horas: number | null;
  errores: string[];
}

export interface ResultadoValidacionCarga {
  totalFilas: number;
  filasValidas: number;
  filasConError: number;
  minutosARegistrar: number;
  puedeImportar: boolean;
  erroresGenerales: string[];
  filas: FilaCargaValidacion[];
}

export interface ItemImportado {
  numeroFila: number;
  folio: string;
  titulo: string;
  idWorkItem: number;
  idProyecto: number;
  esTerminado: boolean;
}

export interface ResultadoImportacionCarga {
  creados: number;
  minutosRegistrados: number;
  items: ItemImportado[];
}

const RUTA = "/api/v1/workitems/carga-masiva";

/** Descarga la plantilla .xlsx con los catalogos vigentes y dispara el guardado en el navegador. */
export async function descargarPlantillaCarga() {
  try {
    const { data } = await http.get<Blob>(`${RUTA}/plantilla`, { responseType: "blob" });
    const url = URL.createObjectURL(data);
    const enlace = document.createElement("a");
    enlace.href = url;
    enlace.download = "Plantilla-carga-workitems.xlsx";
    enlace.click();
    URL.revokeObjectURL(url);
  } catch (error) {
    // Con responseType blob el cuerpo del error llega como Blob: se lee para sacar el mensaje.
    const cuerpo = (error as { response?: { data?: unknown } }).response?.data;
    if (cuerpo instanceof Blob) {
      try {
        const envelope = JSON.parse(await cuerpo.text()) as ApiResponse<unknown>;
        if (envelope.userMessage) throw new ErrorApi(envelope.userMessage, envelope.code);
      } catch (interno) {
        if (interno instanceof ErrorApi) throw interno;
      }
    }
    lanzarErrorApi(error);
  }
}

/**
 * Content-Type se deja "undefined" a proposito: el default de la instancia es application/json
 * y pisaria el boundary multipart que el navegador calcula solo (mismo patron que archivos.ts).
 */
async function enviarArchivo<T>(ruta: string, archivo: File): Promise<{ dato: T; mensaje: string }> {
  const formulario = new FormData();
  formulario.append("archivo", archivo);
  try {
    const { data } = await http.post<ApiResponse<T>>(ruta, formulario, { headers: { "Content-Type": undefined } });
    if (!data.success || data.response === null) {
      throw new ErrorApi(data.userMessage, data.code);
    }
    return { dato: data.response, mensaje: data.userMessage };
  } catch (error) {
    if (error instanceof ErrorApi) throw error;
    lanzarErrorApi(error);
  }
}

/** Revisa el archivo completo; no escribe nada. */
export const validarCarga = (archivo: File) =>
  enviarArchivo<ResultadoValidacionCarga>(`${RUTA}/validar`, archivo);

/** Crea todos los work items del archivo (todo o nada). */
export const importarCarga = (archivo: File) =>
  enviarArchivo<ResultadoImportacionCarga>(`${RUTA}/importar`, archivo);
