import { Fragment, useMemo, useState } from "react";
import {
  Alert, Button, Chip, FormControlLabel, LinearProgress, MenuItem, Paper, Stack, Switch, Tab, Table, TableBody,
  TableCell, TableContainer, TableHead, TableRow, Tabs, TextField, Typography,
} from "@mui/material";
import DownloadIcon from "@mui/icons-material/Download";
import { useQuery } from "@tanstack/react-query";
import {
  descargarReporteExcel, obtenerReporteEstadoProyectos, SEMAFORO, type EstadoProyecto,
} from "../../shared/api/reportes";
import { formatearMinutos } from "../../shared/api/workitems";

type ColorChip = "success" | "warning" | "error" | "default";

const SEMAFOROS: Record<number, { etiqueta: string; color: ColorChip }> = {
  [SEMAFORO.verde]: { etiqueta: "Verde", color: "success" },
  [SEMAFORO.ambar]: { etiqueta: "Ambar", color: "warning" },
  [SEMAFORO.rojo]: { etiqueta: "Rojo", color: "error" },
  [SEMAFORO.gris]: { etiqueta: "Sin calificar", color: "default" },
};

const fecha = (v: string | null) => (v ? new Date(v).toLocaleDateString() : "-");

function TablaProyectos({ proyectos, mantenimiento }: { proyectos: EstadoProyecto[]; mantenimiento: boolean }) {
  const [expandido, setExpandido] = useState<number | null>(null);
  const columnas = mantenimiento ? 9 : 12;
  return (
    <TableContainer component={Paper} variant="outlined">
      <Table size="small">
        <TableHead>
          <TableRow>
            <TableCell>Semaforo</TableCell>
            <TableCell>Proyecto</TableCell>
            <TableCell>Responsable</TableCell>
            <TableCell>Estatus</TableCell>
            {!mantenimiento && <TableCell>Fin plan</TableCell>}
            {!mantenimiento && <TableCell align="right">Atraso (dias)</TableCell>}
            {!mantenimiento && <TableCell align="right">Avance / calendario</TableCell>}
            <TableCell align="right">Abiertos</TableCell>
            <TableCell align="right">Horas / presupuesto</TableCell>
            <TableCell align="right">Bugs</TableCell>
            <TableCell align="right">Riesgos</TableCell>
            <TableCell>Ultima actividad</TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {proyectos.map((p) => {
            const s = SEMAFOROS[p.semaforo] ?? SEMAFOROS[SEMAFORO.gris];
            return (
              <Fragment key={p.idProyecto}>
                <TableRow hover sx={{ cursor: "pointer" }}
                  onClick={() => setExpandido(expandido === p.idProyecto ? null : p.idProyecto)}>
                  <TableCell><Chip size="small" color={s.color} label={s.etiqueta} /></TableCell>
                  <TableCell>{p.clave} - {p.nombre}</TableCell>
                  <TableCell>{p.responsable ?? "-"}</TableCell>
                  <TableCell>{p.estatus}</TableCell>
                  {!mantenimiento && <TableCell>{fecha(p.fechaFinPlan)}</TableCell>}
                  {!mantenimiento && (
                    <TableCell align="right" sx={{ color: p.diasAtraso ? "error.main" : undefined, fontWeight: p.diasAtraso ? 700 : undefined }}>
                      {p.diasAtraso ?? "-"}
                    </TableCell>
                  )}
                  {!mantenimiento && (
                    <TableCell align="right">
                      {p.porcentajeAvance}%{p.porcentajeCalendario != null ? ` / ${p.porcentajeCalendario}%` : ""}
                    </TableCell>
                  )}
                  <TableCell align="right">{p.workItemsAbiertos}</TableCell>
                  <TableCell align="right">
                    {formatearMinutos(p.minutosRegistrados)}{p.minutosPresupuesto > 0 ? ` / ${formatearMinutos(p.minutosPresupuesto)}` : ""}
                  </TableCell>
                  <TableCell align="right">{p.bugsAbiertos}</TableCell>
                  <TableCell align="right" sx={{ color: p.riesgosMaterializados > 0 ? "error.main" : undefined }}>
                    {p.riesgosAbiertos}
                  </TableCell>
                  <TableCell>{fecha(p.ultimaActividad)}</TableCell>
                </TableRow>
                {expandido === p.idProyecto && (
                  <TableRow>
                    <TableCell colSpan={columnas} sx={{ bgcolor: "action.hover" }}>
                      <Stack spacing={0.5}>
                        <Typography variant="body2">
                          <b>Por que:</b> {p.motivos.length > 0 ? p.motivos.join("; ") : "Sin alertas."}
                        </Typography>
                        <Typography variant="body2">
                          <b>Work items:</b> {p.workItemsTerminados} terminados de {p.workItemsTotales}
                          &nbsp;·&nbsp; {p.abiertosVencidos} vencidos &nbsp;·&nbsp; {p.abiertosSinAsignar} sin asignar
                          &nbsp;·&nbsp; {p.abiertosSinCompromiso} sin fecha compromiso
                        </Typography>
                        <Typography variant="body2">
                          <b>Entregas:</b> ultimo release {p.ultimoRelease ? `${p.ultimoRelease} (${fecha(p.fechaUltimoRelease)})` : "ninguno"}
                          &nbsp;·&nbsp; {p.releasesEnPreparacion} en preparacion
                          &nbsp;·&nbsp; {p.terminadosSinRelease} terminados sin release
                        </Typography>
                        <Typography variant="body2">
                          <b>Plan:</b> {fecha(p.fechaInicioPlan)} a {fecha(p.fechaFinPlan)}
                          &nbsp;·&nbsp; <b>Programa:</b> {p.programa ?? "-"}
                          &nbsp;·&nbsp; <b>Riesgos materializados:</b> {p.riesgosMaterializados}
                        </Typography>
                      </Stack>
                    </TableCell>
                  </TableRow>
                )}
              </Fragment>
            );
          })}
          {proyectos.length === 0 && (
            <TableRow><TableCell colSpan={columnas}>
              <Typography color="text.secondary">Sin proyectos con esos filtros.</Typography>
            </TableCell></TableRow>
          )}
        </TableBody>
      </Table>
    </TableContainer>
  );
}

/**
 * R19: estado de los proyectos al momento de abrirlo. Los filtros de programa, responsable y
 * semaforo se aplican en pantalla sobre lo que ya trajo la consulta; solo "incluir cerrados"
 * viaja al servidor. El semaforo y sus motivos los calcula el backend (SemaforoProyecto).
 */
export function ReporteEstadoProyectos() {
  const [incluirCerrados, setIncluirCerrados] = useState(false);
  const [programa, setPrograma] = useState("");
  const [responsable, setResponsable] = useState("");
  const [semaforo, setSemaforo] = useState<number | null>(null);
  const [exportando, setExportando] = useState(false);
  const [pestana, setPestana] = useState(0);

  const consulta = useQuery({
    queryKey: ["reporte-estado-proyectos", incluirCerrados],
    queryFn: () => obtenerReporteEstadoProyectos(incluirCerrados),
  });

  const todos = useMemo(
    () => [...(consulta.data?.proyectos ?? []), ...(consulta.data?.mantenimiento ?? [])], [consulta.data]);
  const programas = useMemo(() => [...new Set(todos.map((p) => p.programa).filter((x): x is string => !!x))].sort(), [todos]);
  const responsables = useMemo(() => [...new Set(todos.map((p) => p.responsable).filter((x): x is string => !!x))].sort(), [todos]);

  const pasa = (p: EstadoProyecto) =>
    (!programa || p.programa === programa) && (!responsable || p.responsable === responsable);
  const generales = (consulta.data?.proyectos ?? []).filter((p) => pasa(p) && (semaforo === null || p.semaforo === semaforo));
  const mantenimiento = (consulta.data?.mantenimiento ?? []).filter(pasa);
  const resumen = consulta.data?.resumen;

  return (
    <Stack spacing={2}>
      <Stack direction="row" spacing={1.5} useFlexGap sx={{ flexWrap: "wrap", alignItems: "center", gap: 1 }}>
        <TextField select size="small" label="Programa" value={programa} sx={{ minWidth: 200 }}
          onChange={(e) => setPrograma(e.target.value)}>
          <MenuItem value="">Todos</MenuItem>
          {programas.map((x) => <MenuItem key={x} value={x}>{x}</MenuItem>)}
        </TextField>
        <TextField select size="small" label="Responsable" value={responsable} sx={{ minWidth: 200 }}
          onChange={(e) => setResponsable(e.target.value)}>
          <MenuItem value="">Todos</MenuItem>
          {responsables.map((x) => <MenuItem key={x} value={x}>{x}</MenuItem>)}
        </TextField>
        <FormControlLabel label="Incluir cerrados y cancelados"
          control={<Switch size="small" checked={incluirCerrados} onChange={(e) => setIncluirCerrados(e.target.checked)} />} />
        <Button size="small" variant="outlined" startIcon={<DownloadIcon />} loading={exportando}
          onClick={async () => {
            setExportando(true);
            try {
              await descargarReporteExcel("estado-proyectos",
                { incluirCerrados: incluirCerrados ? "true" : "false" }, "EstadoProyectos.xlsx");
            } finally { setExportando(false); }
          }}>
          Exportar Excel
        </Button>
      </Stack>

      {consulta.isLoading && <LinearProgress />}
      {consulta.isError && <Alert severity="error">No se pudo cargar el reporte.</Alert>}

      {resumen && consulta.data && (
        <Stack direction="row" spacing={1} useFlexGap sx={{ flexWrap: "wrap", gap: 1, alignItems: "center" }}>
          <Chip size="small" label={`Corte: ${new Date(consulta.data.fechaCorte).toLocaleString()}`} />
          <Chip size="small" variant={semaforo === null ? "filled" : "outlined"} label={`Proyectos: ${resumen.total}`}
            onClick={() => setSemaforo(null)} />
          <Chip size="small" color="success" variant={semaforo === SEMAFORO.verde ? "filled" : "outlined"}
            label={`Verde: ${resumen.verdes}`} onClick={() => setSemaforo(semaforo === SEMAFORO.verde ? null : SEMAFORO.verde)} />
          <Chip size="small" color="warning" variant={semaforo === SEMAFORO.ambar ? "filled" : "outlined"}
            label={`Ambar: ${resumen.ambares}`} onClick={() => setSemaforo(semaforo === SEMAFORO.ambar ? null : SEMAFORO.ambar)} />
          <Chip size="small" color="error" variant={semaforo === SEMAFORO.rojo ? "filled" : "outlined"}
            label={`Rojo: ${resumen.rojos}`} onClick={() => setSemaforo(semaforo === SEMAFORO.rojo ? null : SEMAFORO.rojo)} />
          <Chip size="small" variant={semaforo === SEMAFORO.gris ? "filled" : "outlined"}
            label={`Sin calificar: ${resumen.grises}`} onClick={() => setSemaforo(semaforo === SEMAFORO.gris ? null : SEMAFORO.gris)} />
          <Chip size="small" label={`Sin actividad en 30 dias: ${resumen.sinActividad30Dias}`} />
        </Stack>
      )}

      {consulta.data && (
        <>
          <Tabs value={pestana} onChange={(_, v: number) => setPestana(v)} variant="scrollable" scrollButtons="auto"
            sx={{ borderBottom: 1, borderColor: "divider" }}>
            <Tab label={`Proyectos (${generales.length})`} />
            <Tab label={`Mantenimiento (${mantenimiento.length})`} />
          </Tabs>
          {pestana === 0 && <TablaProyectos proyectos={generales} mantenimiento={false} />}
          {pestana === 1 && (
            <>
              <Typography variant="body2" color="text.secondary">
                No tienen fecha fin: se califican solo por actividad, bugs y riesgos, y no entran al resumen de arriba.
              </Typography>
              <TablaProyectos proyectos={mantenimiento} mantenimiento />
            </>
          )}
        </>
      )}
    </Stack>
  );
}
