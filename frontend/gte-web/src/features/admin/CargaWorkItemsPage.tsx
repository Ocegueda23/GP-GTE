import { useRef, useState } from "react";
import {
  Alert, Box, Button, Chip, CircularProgress, Dialog, DialogActions, DialogContent, DialogContentText,
  DialogTitle, FormControlLabel, Link, MenuItem, Paper, Snackbar, Stack, Switch, Table, TableBody, TableCell,
  TableHead, TableRow, TextField, Typography,
} from "@mui/material";
import { useQuery } from "@tanstack/react-query";
import CheckCircleOutlineIcon from "@mui/icons-material/CheckCircleOutlined";
import DownloadIcon from "@mui/icons-material/Download";
import FactCheckOutlinedIcon from "@mui/icons-material/FactCheckOutlined";
import UploadFileIcon from "@mui/icons-material/UploadFile";
import { Link as RouterLink } from "react-router-dom";
import {
  descargarPlantillaCarga, importarCarga, validarCarga,
  type ResultadoImportacionCarga, type ResultadoValidacionCarga,
} from "../../shared/api/cargaMasiva";
import { agregarContenido, obtenerReleases } from "../../shared/api/entregas";
import { ErrorApi } from "../../shared/api/http";
import { useSesion } from "../../shared/api/sesion";
import { useEsMovil } from "../../shared/hooks/useEsMovil";

const TAMANO_MAXIMO_MB = 5;

const formatoHoras = (minutos: number) => `${(minutos / 60).toLocaleString("es-MX", { maximumFractionDigits: 2 })} h`;

/** Muestra "2026-11-02" como "02/11/2026"; si no es una fecha ISO (texto ilegible del Excel) lo deja tal cual. */
function formatoFecha(valor: string | null) {
  const m = valor?.match(/^(\d{4})-(\d{2})-(\d{2})$/);
  return m ? `${m[3]}/${m[2]}/${m[1]}` : (valor ?? "");
}

/**
 * Carga de work items desde Excel (permiso WI.CargaMasiva): descargar plantilla -> subir
 * archivo -> validar (revisa TODO y marca cada fila) -> importar (todo o nada). El front solo
 * guia el flujo; las reglas viven en el backend, que vuelve a validar al importar.
 */
export function CargaWorkItemsPage() {
  const puede = useSesion((estado) => estado.puede);
  const esMovil = useEsMovil();
  const entradaArchivo = useRef<HTMLInputElement>(null);

  const [archivo, setArchivo] = useState<File | null>(null);
  const [validacion, setValidacion] = useState<ResultadoValidacionCarga | null>(null);
  const [importacion, setImportacion] = useState<ResultadoImportacionCarga | null>(null);
  const [soloErrores, setSoloErrores] = useState(true);
  const [confirmando, setConfirmando] = useState(false);
  const [ocupado, setOcupado] = useState<"plantilla" | "validar" | "importar" | null>(null);
  const [aviso, setAviso] = useState<{ tipo: "success" | "error"; mensaje: string } | null>(null);
  const [idRelease, setIdRelease] = useState("");
  const [asignando, setAsignando] = useState(false);
  const [asignados, setAsignados] = useState<string | null>(null);

  // Solo los terminados pueden entrar a un release (RN-GTE-031) y solo a uno En Preparacion (idEstatus 1).
  const terminados = importacion?.items.filter((i) => i.esTerminado) ?? [];
  const releases = useQuery({
    queryKey: ["carga-releases-abiertos"],
    queryFn: () => obtenerReleases({ idEstatus: 1 }),
    enabled: puede("REL.Crear") && terminados.length > 0,
  });

  if (!puede("WI.CargaMasiva")) {
    return <Alert severity="warning">No tiene permiso para cargar work items desde Excel (WI.CargaMasiva).</Alert>;
  }

  const avisar = (mensaje: string, error = false) => setAviso({ tipo: error ? "error" : "success", mensaje });
  const mensajeDe = (error: unknown, respaldo: string) => (error instanceof ErrorApi ? error.message : respaldo);

  const descargarPlantilla = async () => {
    setOcupado("plantilla");
    try {
      await descargarPlantillaCarga();
    } catch (error) {
      avisar(mensajeDe(error, "No se pudo descargar la plantilla."), true);
    } finally {
      setOcupado(null);
    }
  };

  const elegirArchivo = (nuevo: File | null) => {
    setValidacion(null);
    setImportacion(null);
    if (!nuevo) {
      setArchivo(null);
      return;
    }
    if (!nuevo.name.toLowerCase().endsWith(".xlsx")) {
      setArchivo(null);
      avisar("Solo se admiten archivos .xlsx. Descargue la plantilla y capture sobre ella.", true);
      return;
    }
    if (nuevo.size > TAMANO_MAXIMO_MB * 1024 * 1024) {
      setArchivo(null);
      avisar(`El archivo excede ${TAMANO_MAXIMO_MB} MB.`, true);
      return;
    }
    setArchivo(nuevo);
  };

  const validar = async () => {
    if (!archivo) return;
    setOcupado("validar");
    setImportacion(null);
    try {
      const { dato } = await validarCarga(archivo);
      setValidacion(dato);
      setSoloErrores(dato.filasConError > 0);
    } catch (error) {
      setValidacion(null);
      avisar(mensajeDe(error, "No se pudo validar el archivo."), true);
    } finally {
      setOcupado(null);
    }
  };

  const importar = async () => {
    if (!archivo) return;
    setConfirmando(false);
    setOcupado("importar");
    try {
      const { dato, mensaje } = await importarCarga(archivo);
      setImportacion(dato);
      setAsignados(null);
      setIdRelease("");
      setValidacion(null);
      setArchivo(null);
      if (entradaArchivo.current) entradaArchivo.current.value = "";
      avisar(mensaje);
    } catch (error) {
      avisar(mensajeDe(error, "No se pudo importar el archivo."), true);
    } finally {
      setOcupado(null);
    }
  };

  const asignarARelease = async () => {
    const release = releases.data?.find((r) => String(r.idRelease) === idRelease);
    if (!release) return;
    setAsignando(true);
    try {
      await agregarContenido(release.idRelease, terminados.map((i) => i.idWorkItem));
      setAsignados(`${terminados.length} work item(s) asignados al release ${release.version}${release.folio ? ` (${release.folio})` : ""}.`);
      avisar("Work items asignados al release.");
    } catch (error) {
      avisar(mensajeDe(error, "No se pudieron asignar los work items al release."), true);
    } finally {
      setAsignando(false);
    }
  };

  const filasVisibles = validacion
    ? validacion.filas.filter((f) => !soloErrores || f.errores.length > 0)
    : [];

  return (
    <Stack spacing={2.5} sx={{ maxWidth: 1200 }}>
      <Box>
        <Typography variant="h5" component="h1">Carga de work items</Typography>
        <Typography variant="body2" color="text.secondary">
          Cargue trabajo ya realizado desde Excel, con fechas de inicio y fin y las horas trabajadas.
          Las horas se registran a nombre de la persona asignada.
        </Typography>
      </Box>

      <Paper variant="outlined" sx={{ p: 2 }}>
        <Stack spacing={2}>
          <Typography variant="subtitle1" sx={{ fontWeight: 600 }}>1. Descargue la plantilla</Typography>
          <Typography variant="body2" color="text.secondary">
            Trae listas desplegables con los proyectos, tipos, prioridades, complejidades y personas vigentes,
            y una hoja de instrucciones. Descargue una nueva cada vez para tener los catalogos al dia.
          </Typography>
          <Box>
            <Button
              variant="outlined"
              startIcon={ocupado === "plantilla" ? <CircularProgress size={18} /> : <DownloadIcon />}
              disabled={ocupado !== null}
              onClick={descargarPlantilla}
              sx={{ minHeight: 44, width: { xs: "100%", sm: "auto" } }}
            >
              Descargar plantilla
            </Button>
          </Box>
        </Stack>
      </Paper>

      <Paper variant="outlined" sx={{ p: 2 }}>
        <Stack spacing={2}>
          <Typography variant="subtitle1" sx={{ fontWeight: 600 }}>2. Suba el archivo y valídelo</Typography>
          <Typography variant="body2" color="text.secondary">
            Hasta 500 filas y {TAMANO_MAXIMO_MB} MB, formato .xlsx. Validar revisa todo el archivo y no crea nada.
          </Typography>

          <input
            ref={entradaArchivo}
            type="file"
            hidden
            accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
            onChange={(e) => elegirArchivo(e.target.files?.[0] ?? null)}
          />
          <Stack direction={{ xs: "column", sm: "row" }} spacing={1.5} sx={{ alignItems: { sm: "center" } }}>
            <Button
              variant="outlined"
              startIcon={<UploadFileIcon />}
              disabled={ocupado !== null}
              onClick={() => entradaArchivo.current?.click()}
              sx={{ minHeight: 44 }}
            >
              {archivo ? "Cambiar archivo" : "Seleccionar archivo"}
            </Button>
            <Typography variant="body2" sx={{ wordBreak: "break-all" }}>
              {archivo ? `${archivo.name} (${(archivo.size / 1024).toFixed(0)} KB)` : "Ningun archivo seleccionado"}
            </Typography>
            <Box sx={{ flexGrow: 1 }} />
            <Button
              variant="contained"
              startIcon={ocupado === "validar" ? <CircularProgress size={18} color="inherit" /> : <FactCheckOutlinedIcon />}
              disabled={!archivo || ocupado !== null}
              onClick={validar}
              sx={{ minHeight: 44 }}
            >
              Validar archivo
            </Button>
          </Stack>

          {validacion && (
            <>
              {validacion.erroresGenerales.length > 0 && (
                <Alert severity="error">
                  <Stack spacing={0.5}>
                    {validacion.erroresGenerales.map((e) => <span key={e}>{e}</span>)}
                  </Stack>
                </Alert>
              )}

              {validacion.erroresGenerales.length === 0 && (
                <>
                  <Stack direction="row" sx={{ flexWrap: "wrap", gap: 1 }}>
                    <Chip label={`${validacion.totalFilas} filas`} />
                    <Chip color="success" variant={validacion.filasValidas > 0 ? "filled" : "outlined"}
                      label={`${validacion.filasValidas} validas`} />
                    <Chip color="error" variant={validacion.filasConError > 0 ? "filled" : "outlined"}
                      label={`${validacion.filasConError} con error`} />
                    {validacion.puedeImportar && <Chip label={`${formatoHoras(validacion.minutosARegistrar)} por registrar`} />}
                  </Stack>

                  {validacion.puedeImportar ? (
                    <Alert severity="success">
                      El archivo no tiene errores. Revise el resumen y pulse Importar: se crearan
                      {" "}{validacion.totalFilas} work item(s).
                    </Alert>
                  ) : (
                    <Alert severity="error">
                      Corrija las filas marcadas en el Excel, guarde y vuelva a subir el archivo. No se importa
                      nada mientras quede un error (la carga es de todo o nada).
                    </Alert>
                  )}

                  <FormControlLabel
                    control={<Switch checked={soloErrores} onChange={(e) => setSoloErrores(e.target.checked)} />}
                    label="Mostrar solo filas con error"
                  />

                  <Box sx={{ overflowX: "auto" }}>
                    <Table size="small" aria-label="Resultado de la validacion">
                      <TableHead>
                        <TableRow>
                          <TableCell>Fila</TableCell>
                          <TableCell>Proyecto</TableCell>
                          <TableCell>Titulo</TableCell>
                          <TableCell>Asignado</TableCell>
                          <TableCell>Estatus</TableCell>
                          <TableCell>Inicio</TableCell>
                          <TableCell>Fin</TableCell>
                          <TableCell align="right">Horas</TableCell>
                          <TableCell>Resultado</TableCell>
                        </TableRow>
                      </TableHead>
                      <TableBody>
                        {filasVisibles.map((f) => {
                          const conError = f.errores.length > 0;
                          return (
                            <TableRow key={f.numeroFila} sx={conError ? { bgcolor: "error.light", "& td": { color: "error.contrastText" } } : undefined}>
                              <TableCell>{f.numeroFila}</TableCell>
                              <TableCell>{f.proyecto}</TableCell>
                              <TableCell sx={{ minWidth: 200 }}>{f.titulo}</TableCell>
                              <TableCell>{f.asignado}</TableCell>
                              <TableCell>{f.estatus}</TableCell>
                              <TableCell>{formatoFecha(f.fechaInicio)}</TableCell>
                              <TableCell>{formatoFecha(f.fechaFin)}</TableCell>
                              <TableCell align="right">{f.horas ?? ""}</TableCell>
                              <TableCell sx={{ minWidth: 280 }}>
                                {conError ? (
                                  <Stack component="ul" spacing={0.25} sx={{ m: 0, pl: 2 }}>
                                    {f.errores.map((e) => <li key={e}>{e}</li>)}
                                  </Stack>
                                ) : (
                                  <Stack direction="row" spacing={0.5} sx={{ alignItems: "center" }}>
                                    <CheckCircleOutlineIcon fontSize="small" color="success" />
                                    <span>Lista</span>
                                  </Stack>
                                )}
                              </TableCell>
                            </TableRow>
                          );
                        })}
                        {filasVisibles.length === 0 && (
                          <TableRow>
                            <TableCell colSpan={9} align="center">
                              <Typography variant="body2" color="text.secondary">No hay filas que mostrar.</Typography>
                            </TableCell>
                          </TableRow>
                        )}
                      </TableBody>
                    </Table>
                  </Box>
                </>
              )}
            </>
          )}
        </Stack>
      </Paper>

      <Paper variant="outlined" sx={{ p: 2 }}>
        <Stack spacing={2}>
          <Typography variant="subtitle1" sx={{ fontWeight: 600 }}>3. Importe</Typography>
          <Typography variant="body2" color="text.secondary">
            Disponible cuando el archivo validado no tiene errores. Al importar se vuelve a validar y se crean
            los work items con su historial y su tiempo registrado.
          </Typography>
          <Box>
            <Button
              variant="contained"
              color="success"
              startIcon={ocupado === "importar" ? <CircularProgress size={18} color="inherit" /> : <CheckCircleOutlineIcon />}
              disabled={!validacion?.puedeImportar || ocupado !== null}
              onClick={() => setConfirmando(true)}
              sx={{ minHeight: 44, width: { xs: "100%", sm: "auto" } }}
            >
              {validacion?.puedeImportar ? `Importar ${validacion.totalFilas} work items` : "Importar"}
            </Button>
          </Box>

          {importacion && (
            <Alert severity="success">
              <Stack spacing={1}>
                <span>
                  Se crearon {importacion.creados} work item(s) con {formatoHoras(importacion.minutosRegistrados)} registradas.
                </span>
                <Stack direction="row" sx={{ flexWrap: "wrap", gap: 1 }}>
                  {importacion.items.map((i) => (
                    <Chip
                      key={i.folio}
                      size="small"
                      component={RouterLink}
                      to={`/wi/${i.folio}`}
                      clickable
                      label={i.folio}
                      title={i.titulo}
                    />
                  ))}
                </Stack>
                <Link component={RouterLink} to="/trabajo" underline="always">Ir a la bandeja de trabajo</Link>
              </Stack>
            </Alert>
          )}
        </Stack>
      </Paper>

      {importacion && puede("REL.Crear") && (
        <Paper variant="outlined" sx={{ p: 2 }}>
          <Stack spacing={2}>
            <Typography variant="subtitle1" sx={{ fontWeight: 600 }}>4. Asigne a un release (opcional)</Typography>
            {terminados.length === 0 ? (
              <Typography variant="body2" color="text.secondary">
                Ninguno de los work items cargados esta Terminado; solo los terminados pueden entrar a un release.
              </Typography>
            ) : asignados ? (
              <Alert severity="success">{asignados}</Alert>
            ) : (
              <>
                <Typography variant="body2" color="text.secondary">
                  Los {terminados.length} work item(s) Terminado(s) de esta carga se agregan al release que elija
                  (solo releases En Preparacion). Los Pendientes no se asignan.
                </Typography>
                <Stack direction={{ xs: "column", sm: "row" }} spacing={1.5}>
                  <TextField
                    select size="small" label="Release" value={idRelease}
                    onChange={(e) => setIdRelease(e.target.value)}
                    sx={{ minWidth: { xs: "100%", sm: 320 } }}
                    helperText={releases.data?.length === 0 ? "No hay releases En Preparacion." : undefined}
                  >
                    {(releases.data ?? []).map((r) => (
                      <MenuItem key={r.idRelease} value={String(r.idRelease)}>
                        {r.claveProyecto} - {r.version}{r.folio ? ` (${r.folio})` : ""}
                      </MenuItem>
                    ))}
                  </TextField>
                  <Button
                    variant="contained"
                    disabled={!idRelease || asignando}
                    startIcon={asignando ? <CircularProgress size={18} color="inherit" /> : undefined}
                    onClick={asignarARelease}
                    sx={{ minHeight: 44 }}
                  >
                    Asignar al release
                  </Button>
                </Stack>
              </>
            )}
          </Stack>
        </Paper>
      )}

      <Dialog open={confirmando} onClose={() => setConfirmando(false)} fullScreen={esMovil}>
        <DialogTitle>Importar work items</DialogTitle>
        <DialogContent>
          <DialogContentText>
            Se crearan {validacion?.totalFilas} work item(s) y se registraran {formatoHoras(validacion?.minutosARegistrar ?? 0)}
            {" "}de tiempo a nombre de las personas asignadas. Si cualquier fila fallara al guardar, no se creara ninguno.
            Esta carga no se puede deshacer desde esta pantalla.
          </DialogContentText>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setConfirmando(false)} sx={{ minHeight: 44 }}>Cancelar</Button>
          <Button variant="contained" color="success" onClick={importar} sx={{ minHeight: 44 }}>Importar</Button>
        </DialogActions>
      </Dialog>

      <Snackbar open={aviso !== null} autoHideDuration={6000} onClose={() => setAviso(null)}>
        {aviso ? <Alert severity={aviso.tipo} onClose={() => setAviso(null)}>{aviso.mensaje}</Alert> : undefined}
      </Snackbar>
    </Stack>
  );
}
