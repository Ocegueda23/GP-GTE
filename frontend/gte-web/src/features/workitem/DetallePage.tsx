import { useState } from "react";
import { Link as RouterLink, useParams } from "react-router-dom";
import {
  Alert, Box, Button, Chip, Divider, LinearProgress, Link, Paper, Snackbar,
  Stack, Tab, Table, TableBody, TableCell, TableHead, TableRow, Tabs, Typography,
} from "@mui/material";
import ArrowBackIcon from "@mui/icons-material/ArrowBack";
import EditIcon from "@mui/icons-material/Edit";
import { useQuery } from "@tanstack/react-query";
import {
  formatearMinutos, obtenerCatalogosBandeja, obtenerTiempos, obtenerWorkItem,
} from "../../shared/api/workitems";
import { useEsMovil } from "../../shared/hooks/useEsMovil";
import { useSesion } from "../../shared/api/sesion";
import { ContenidoEnriquecido } from "../../shared/editor/ContenidoEnriquecido";
import { ModalTiempo } from "../trabajo/ModalTiempo";
import { BotonesAcciones } from "./BotonesAcciones";
import { ModalEditarWorkItem } from "./ModalEditarWorkItem";
import { PanelRevisiones } from "./PanelRevisiones";
import { PanelAdjuntos } from "./PanelAdjuntos";
import { PanelComentarios } from "./PanelComentarios";
import { PanelPruebas } from "./PanelPruebas";
import { PanelSubtareas } from "./PanelSubtareas";

const ESTATUS_TERMINADO = 6;

function formatearFecha(iso: string | null): string {
  if (!iso) return "-";
  // DateOnly (yyyy-MM-dd) se interpreta como UTC; forzar hora local
  const fecha = iso.length === 10 ? new Date(iso + "T00:00:00") : new Date(iso);
  return fecha.toLocaleDateString("es-MX", { day: "2-digit", month: "short", year: "numeric" });
}

/** En movil la etiqueta va arriba del valor: lado a lado en 360 px el valor se parte a la mitad. */
function Campo({ etiqueta, valor, resaltar }: { etiqueta: string; valor: string; resaltar?: boolean }) {
  return (
    <Box sx={{
      display: "flex", flexDirection: { xs: "column", sm: "row" },
      justifyContent: "space-between", gap: { xs: 0, sm: 2 }, py: 0.5,
    }}>
      <Typography variant="body2" color="text.secondary">{etiqueta}</Typography>
      <Typography variant="body2" sx={{
        fontWeight: 600, color: resaltar ? "error.main" : undefined,
        textAlign: { xs: "left", sm: "right" }, wordBreak: "break-word",
      }}>
        {valor}
      </Typography>
    </Box>
  );
}

/** P04 - Detalle de WorkItem (sucesor de FrmDetalle/FrmTareaSTS unificados). */
export function DetallePage() {
  const { folio = "" } = useParams();
  const [pestana, setPestana] = useState(0);
  const [modalTiempo, setModalTiempo] = useState(false);
  const [modalEditar, setModalEditar] = useState(false);
  const [aviso, setAviso] = useState<{ tipo: "success" | "error"; mensaje: string } | null>(null);
  const sesion = useSesion((estado) => estado.sesion);
  const puede = useSesion((estado) => estado.puede);
  const esMovil = useEsMovil();

  const detalle = useQuery({
    queryKey: ["workitem", folio],
    queryFn: () => obtenerWorkItem(folio),
    enabled: folio.length > 0,
  });

  const catalogos = useQuery({
    queryKey: ["catalogos-bandeja"], queryFn: obtenerCatalogosBandeja, staleTime: 5 * 60_000,
  });

  const tiempos = useQuery({
    queryKey: ["tiempos", detalle.data?.idWorkItem],
    queryFn: () => obtenerTiempos(detalle.data!.idWorkItem),
    enabled: detalle.data !== undefined && pestana === 1,
  });

  if (detalle.isError) {
    return (
      <Box sx={{ p: 3 }}>
        <Alert severity="error">{(detalle.error as Error).message}</Alert>
      </Box>
    );
  }
  const item = detalle.data;
  if (!item) {
    return <Box sx={{ p: 3 }}><LinearProgress /></Box>;
  }

  const consumo = item.minutosPresupuesto
    ? Math.min(100, Math.round(((item.minutosInvertidos ?? 0) / item.minutosPresupuesto) * 100))
    : null;

  // El backend siempre revalida cada regla al guardar; aqui solo se oculta el boton
  // cuando ni siquiera valdria la pena abrir el formulario (nada se podria guardar).
  const esTerminado = item.idEstatus === ESTATUS_TERMINADO && !puede("WI.ModificarTerminado");
  const esAjeno = item.idAsignado !== null && item.idAsignado !== sesion?.idUsuario
    && !puede("WI.ModificarAjeno");
  // Un release Aprobado/Liberado congela el elemento por completo (el backend lo rechaza
  // aunque se tenga WI.ModificarTerminado), asi que tampoco se ofrecen las acciones.
  const soloLectura = item.congeladoPorRelease;
  const puedeEditar = !esTerminado && !esAjeno && !soloLectura;

  return (
    <Box sx={{ p: { xs: 1.5, sm: 2 } }}>
      <Link component={RouterLink} to="/trabajo" underline="hover"
        sx={{ display: "inline-flex", alignItems: "center", gap: 0.5, mb: 1 }}>
        <ArrowBackIcon fontSize="small" /> Bandeja de trabajo
      </Link>

      <Paper variant="outlined" sx={{ p: 2, mb: 2 }}>
        <Stack direction={{ xs: "column", md: "row" }} spacing={1} sx={{ justifyContent: "space-between" }}>
          <Box>
            <Stack direction="row" spacing={1.5} useFlexGap sx={{ alignItems: "center", flexWrap: "wrap" }}>
              <Typography variant="h6" sx={{ fontWeight: 700 }}>{item.folio}</Typography>
              <Chip size="small" label={item.tipo} variant="outlined" />
              <Chip size="small" label={item.estatus}
                color={item.idEstatus === 2 ? "success" : item.idEstatus === 4 ? "warning" : "default"} />
              {item.esVencida && <Chip size="small" label="Vencida" color="error" />}
            </Stack>
            <Typography variant="h6" sx={{ fontWeight: 400, mt: 0.5 }}>{item.titulo}</Typography>
            <Typography variant="body2" color="text.secondary">
              {item.claveProyecto} - {item.proyecto}
            </Typography>
          </Box>
          {/* En movil Editar toma su propio renglon y las acciones de workflow el de
              abajo; en una fila sola quedan botones de dos centimetros. */}
          <Stack direction={{ xs: "column", sm: "row" }}
            sx={{ pt: 0.5, alignItems: { xs: "stretch", sm: "flex-start" }, flexWrap: "wrap", gap: 1 }}>
            {puedeEditar && (
              <Button size={esMovil ? "medium" : "small"} variant="outlined"
                startIcon={<EditIcon fontSize="small" />}
                onClick={() => setModalEditar(true)}>
                Editar
              </Button>
            )}
            {!soloLectura && (
              <BotonesAcciones
                idWorkItem={item.idWorkItem}
                folio={item.folio}
                alExito={(mensaje) => setAviso({ tipo: "success", mensaje })}
                alError={(mensaje) => setAviso({ tipo: "error", mensaje })}
              />
            )}
          </Stack>
        </Stack>
        {soloLectura && item.idRelease !== null && (
          <Alert severity="info" sx={{ mt: 1.5 }}>
            Este elemento pertenece al release{" "}
            <Link component={RouterLink} to={`/releases/${item.idRelease}`}>{item.release}</Link>,
            que ya esta aprobado o liberado: es de solo lectura. Cualquier cambio se registra
            como un elemento nuevo.
          </Alert>
        )}
      </Paper>

      <Box sx={{ display: "flex", gap: 2, flexDirection: { xs: "column", md: "row" } }}>
        <Paper variant="outlined" sx={{ flex: 2, p: 2 }}>
          {/* Scrollable: las seis pestanas no caben en el ancho de un celular. */}
          <Tabs value={pestana} onChange={(_, valor) => setPestana(valor)} sx={{ mb: 2 }}
            variant="scrollable" scrollButtons="auto" allowScrollButtonsMobile>
            <Tab label="Descripcion" />
            <Tab label="Tiempo" />
            <Tab label={item.revisionesPendientes > 0
              ? `Revisiones (${item.revisionesPendientes})`
              : "Revisiones"} />
            <Tab label="Pruebas" />
            <Tab label="Adjuntos" />
            <Tab label="Subtareas" />
          </Tabs>

          {pestana === 0 && (
            <Box>
              <Typography variant="subtitle2" sx={{ mb: 1 }}>Descripcion</Typography>
              {item.descripcion?.trim() ? (
                <Box sx={{ mb: 3 }}>
                  <ContenidoEnriquecido html={item.descripcion} />
                </Box>
              ) : (
                <Typography variant="body2" sx={{ mb: 3 }}>Sin descripcion.</Typography>
              )}
              <Typography variant="subtitle2" sx={{ mb: 1 }}>Criterios de aceptacion</Typography>
              <Typography variant="body2" sx={{ whiteSpace: "pre-wrap" }}>
                {item.criteriosAceptacion?.trim() || "Sin criterios capturados."}
              </Typography>
            </Box>
          )}

          {pestana === 1 && (
            <Box>
              <Stack direction="row" sx={{ justifyContent: "space-between", alignItems: "center", mb: 1 }}>
                <Typography variant="subtitle2">Registros de tiempo</Typography>
                {!soloLectura && (
                  <Button size="small" variant="contained" onClick={() => setModalTiempo(true)}>
                    Registrar tiempo
                  </Button>
                )}
              </Stack>
              {/* Cinco columnas no caben en un celular: la tabla scrollea dentro de su
                  caja en vez de estirar la pantalla completa. */}
              <Box sx={{ overflowX: "auto" }}>
              <Table size="small" sx={{ minWidth: 480 }}>
                <TableHead>
                  <TableRow sx={{ "& th": { fontWeight: 700 } }}>
                    <TableCell>Fecha</TableCell>
                    <TableCell align="right">Minutos</TableCell>
                    <TableCell>Descripcion</TableCell>
                    <TableCell>Usuario</TableCell>
                    <TableCell>Origen</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {tiempos.data?.length === 0 && (
                    <TableRow>
                      <TableCell colSpan={5}>
                        <Typography variant="body2" color="text.secondary" sx={{ py: 2, textAlign: "center" }}>
                          Sin registros de tiempo. El cierre exige avance registrado.
                        </Typography>
                      </TableCell>
                    </TableRow>
                  )}
                  {tiempos.data?.map((registro) => (
                    <TableRow key={registro.idRegistroTiempo}>
                      <TableCell>{formatearFecha(registro.fecha)}</TableCell>
                      <TableCell align="right">{formatearMinutos(registro.minutos)}</TableCell>
                      <TableCell>{registro.descripcion ?? "-"}</TableCell>
                      <TableCell>{registro.usuario}</TableCell>
                      <TableCell>
                        {registro.folioOrigen
                          ? <Chip size="small" variant="outlined" label={registro.folioOrigen} />
                          : "-"}
                      </TableCell>
                    </TableRow>
                  ))}
                  {tiempos.data && tiempos.data.length > 0 && (
                    <TableRow>
                      <TableCell sx={{ fontWeight: 700 }}>Total</TableCell>
                      <TableCell align="right" sx={{ fontWeight: 700 }}>
                        {formatearMinutos(tiempos.data.reduce((total, r) => total + r.minutos, 0))}
                      </TableCell>
                      <TableCell colSpan={3} />
                    </TableRow>
                  )}
                </TableBody>
              </Table>
              </Box>
            </Box>
          )}

          {pestana === 2 && (
            <PanelRevisiones
              idWorkItem={item.idWorkItem}
              folio={item.folio}
              soloLectura={soloLectura}
              alExito={(mensaje) => setAviso({ tipo: "success", mensaje })}
              alError={(mensaje) => setAviso({ tipo: "error", mensaje })}
            />
          )}

          {pestana === 3 && (
            <PanelPruebas
              idWorkItem={item.idWorkItem}
              idProyecto={item.idProyecto}
              soloLectura={soloLectura}
              alExito={(mensaje) => setAviso({ tipo: "success", mensaje })}
              alError={(mensaje) => setAviso({ tipo: "error", mensaje })}
            />
          )}

          {pestana === 4 && (
            <PanelAdjuntos
              idWorkItem={item.idWorkItem}
              soloLectura={soloLectura}
              alExito={(mensaje) => setAviso({ tipo: "success", mensaje })}
              alError={(mensaje) => setAviso({ tipo: "error", mensaje })}
            />
          )}

          {pestana === 5 && (
            <PanelSubtareas
              idWorkItem={item.idWorkItem}
              folio={item.folio}
              idProyecto={item.idProyecto}
              catalogos={catalogos.data}
              alExito={(mensaje) => setAviso({ tipo: "success", mensaje })}
              alError={(mensaje) => setAviso({ tipo: "error", mensaje })}
            />
          )}

          <PanelComentarios
            idWorkItem={item.idWorkItem}
            soloLectura={soloLectura}
            alError={(mensaje) => setAviso({ tipo: "error", mensaje })}
          />
        </Paper>

        <Paper variant="outlined" sx={{ flex: 1, p: 2, alignSelf: "flex-start", minWidth: 280 }}>
          <Typography variant="subtitle2" sx={{ mb: 1 }}>Datos</Typography>
          {/* Solo aparece en subtareas: desde una subtarea siempre se acaba necesitando
              volver a la tarea que la origino. */}
          {item.idPadre !== null && (
            <Box sx={{ display: "flex", justifyContent: "space-between", gap: 2, py: 0.5 }}>
              <Typography variant="body2" color="text.secondary">Tarea padre</Typography>
              <Link component={RouterLink} to={`/wi/${item.folioPadre}`} underline="hover"
                variant="body2" sx={{ fontWeight: 600, textAlign: "right" }}
                title={item.tituloPadre ?? undefined}>
                {item.folioPadre} - {item.tituloPadre}
              </Link>
            </Box>
          )}
          <Campo etiqueta="Asignado" valor={item.asignado ?? "-"} />
          <Campo etiqueta="Solicitante" valor={item.solicitante ?? "-"} />
          {item.usuarioSolicitante && (
            <Campo etiqueta="Usuario solicitante" valor={item.usuarioSolicitante} />
          )}
          <Campo etiqueta="Prioridad" valor={item.prioridad} />
          <Campo etiqueta="Complejidad" valor={item.complejidad ?? "-"} />
          <Campo etiqueta="Sprint" valor={item.folioSprint ?? item.sprint ?? "-"} />
          <Campo etiqueta="Compromiso" valor={formatearFecha(item.fechaCompromiso)} resaltar={item.esVencida} />
          <Campo etiqueta="Inicio" valor={formatearFecha(item.fechaInicio)} />
          <Campo etiqueta="Fin" valor={formatearFecha(item.fechaFin)} />
          <Campo etiqueta="Registro" valor={formatearFecha(item.fechaRegistro)} />
          <Campo etiqueta="Puntos" valor={item.puntosHistoria?.toString() ?? "-"} />
          <Divider sx={{ my: 1.5 }} />
          <Campo etiqueta="Presupuesto" valor={formatearMinutos(item.minutosPresupuesto)} />
          <Campo etiqueta="Invertido" valor={formatearMinutos(item.minutosInvertidos)} />
          {consumo !== null && (
            <Box sx={{ mt: 1 }}>
              <LinearProgress
                variant="determinate"
                value={consumo}
                color={consumo < 80 ? "success" : consumo < 100 ? "warning" : "error"}
              />
              <Typography variant="caption" color="text.secondary">{consumo}% del presupuesto</Typography>
            </Box>
          )}
          {item.revisionesPendientes > 0 && (
            <Alert severity="warning" sx={{ mt: 2 }}>
              {item.revisionesPendientes === 1
                ? "1 hallazgo sin corregir bloquea el cierre."
                : `${item.revisionesPendientes} hallazgos sin corregir bloquean el cierre.`}
            </Alert>
          )}
        </Paper>
      </Box>

      <ModalTiempo
        abierto={modalTiempo}
        item={{ idWorkItem: item.idWorkItem, folio: item.folio }}
        alCerrar={() => setModalTiempo(false)}
        alExito={(mensaje) => setAviso({ tipo: "success", mensaje })}
        alError={(mensaje) => setAviso({ tipo: "error", mensaje })}
      />

      <ModalEditarWorkItem
        abierto={modalEditar}
        item={item}
        catalogos={catalogos.data}
        alCerrar={() => setModalEditar(false)}
        alExito={(mensaje) => setAviso({ tipo: "success", mensaje })}
        alError={(mensaje) => setAviso({ tipo: "error", mensaje })}
      />

      <Snackbar
        open={aviso !== null}
        autoHideDuration={5000}
        onClose={() => setAviso(null)}
        anchorOrigin={{ vertical: "bottom", horizontal: "center" }}
      >
        <Alert severity={aviso?.tipo ?? "success"} variant="filled" onClose={() => setAviso(null)}>
          {aviso?.mensaje}
        </Alert>
      </Snackbar>
    </Box>
  );
}
