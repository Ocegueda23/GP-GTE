import { useMemo, useState } from "react";
import {
  Alert, Box, LinearProgress, Paper, Stack, Table, TableBody, TableCell, TableContainer, TableHead,
  TableRow, TextField, ToggleButton, ToggleButtonGroup, Tooltip, Typography,
} from "@mui/material";
import { useQuery } from "@tanstack/react-query";
import { ComboBuscable } from "../../shared/components/ComboBuscable";
import { obtenerCatalogosAdministracion, obtenerProyectos } from "../../shared/api/administracion";
import { obtenerCostoConsulta, type AgruparCosto } from "../../shared/api/costeo";
import { obtenerReleases } from "../../shared/api/entregas";
import { obtenerSprints } from "../../shared/api/planeacion";

const formatearMoneda = (n: number) => n.toLocaleString("es-MX", { style: "currency", currency: "MXN" });

function primerDiaMes(): string {
  const hoy = new Date();
  return `${hoy.getFullYear()}-${String(hoy.getMonth() + 1).padStart(2, "0")}-01`;
}
const hoyIso = () => new Date().toISOString().slice(0, 10);

const ETIQUETA: Record<AgruparCosto, string> = {
  proyecto: "Proyecto", sprint: "Sprint", release: "Release", ingeniero: "Ingeniero",
};

/**
 * Consulta de costo del tiempo registrado (horas x tarifa vigente del nivel de quien lo capturo)
 * en un rango de fechas, agrupado por proyecto, sprint, release o ingeniero. Los filtros se
 * combinan: por ejemplo, el costo por ingeniero dentro de un release.
 */
export function ConsultaCostoSeccion() {
  const [agruparPor, setAgruparPor] = useState<AgruparCosto>("proyecto");
  const [desde, setDesde] = useState(primerDiaMes());
  const [hasta, setHasta] = useState(hoyIso());
  const [idProyecto, setIdProyecto] = useState<number | "">("");
  const [idSprint, setIdSprint] = useState<number | "">("");
  const [idRelease, setIdRelease] = useState<number | "">("");
  const [idUsuario, setIdUsuario] = useState<number | "">("");

  const catalogos = useQuery({ queryKey: ["catalogos-admin"], queryFn: obtenerCatalogosAdministracion, staleTime: 5 * 60_000 });
  const proyectos = useQuery({ queryKey: ["proyectos"], queryFn: () => obtenerProyectos() });
  const sprints = useQuery({ queryKey: ["sprints-costo"], queryFn: () => obtenerSprints() });
  const releases = useQuery({ queryKey: ["releases-costo"], queryFn: () => obtenerReleases() });

  const opcionesProyecto = useMemo(
    () => (proyectos.data ?? []).map((p) => ({ valor: p.idProyecto, etiqueta: `${p.clave} - ${p.nombre}` })), [proyectos.data]);
  const opcionesSprint = useMemo(
    () => (sprints.data ?? []).map((s) => ({ valor: s.idSprint, etiqueta: s.folio ? `${s.folio} - ${s.nombre}` : s.nombre })), [sprints.data]);
  const opcionesRelease = useMemo(
    () => (releases.data ?? []).map((r) => ({ valor: r.idRelease, etiqueta: `${r.folio ?? r.version} - ${r.proyecto}` })), [releases.data]);
  const opcionesUsuario = useMemo(
    () => (catalogos.data?.usuarios ?? []).map((u) => ({ valor: u.id, etiqueta: u.nombre })), [catalogos.data]);

  const filtro = {
    agruparPor, desde, hasta,
    idProyecto: idProyecto === "" ? null : idProyecto,
    idSprint: idSprint === "" ? null : idSprint,
    idRelease: idRelease === "" ? null : idRelease,
    idUsuario: idUsuario === "" ? null : idUsuario,
  };
  const consulta = useQuery({
    queryKey: ["costo-consulta", filtro],
    queryFn: () => obtenerCostoConsulta(filtro),
    enabled: desde !== "" && hasta !== "" && desde <= hasta,
  });

  const conFolio = agruparPor === "sprint" || agruparPor === "release";

  return (
    <Box sx={{ mt: 4 }}>
      <Typography variant="subtitle1" sx={{ fontWeight: 700, mb: 1 }}>Consulta de costo</Typography>
      <Stack direction="row" spacing={1.5} useFlexGap sx={{ flexWrap: "wrap", rowGap: 1.5, alignItems: "center", mb: 2 }}>
        <ToggleButtonGroup size="small" exclusive value={agruparPor}
          onChange={(_, v: AgruparCosto | null) => { if (v) setAgruparPor(v); }}>
          {(Object.keys(ETIQUETA) as AgruparCosto[]).map((k) => (
            <ToggleButton key={k} value={k}>{ETIQUETA[k]}</ToggleButton>
          ))}
        </ToggleButtonGroup>
        <TextField size="small" type="date" label="Desde" value={desde} onChange={(e) => setDesde(e.target.value)}
          slotProps={{ inputLabel: { shrink: true } }} sx={{ width: 160 }} />
        <TextField size="small" type="date" label="Hasta" value={hasta} onChange={(e) => setHasta(e.target.value)}
          slotProps={{ inputLabel: { shrink: true } }} sx={{ width: 160 }} />
      </Stack>
      <Stack direction="row" spacing={1.5} useFlexGap sx={{ flexWrap: "wrap", rowGap: 1.5, mb: 2 }}>
        <ComboBuscable label="Proyecto" value={idProyecto} onChange={(v) => setIdProyecto(v as number | "")}
          opciones={[{ valor: "", etiqueta: "Todos" }, ...opcionesProyecto]} sx={{ minWidth: { xs: "100%", sm: 220 } }} />
        <ComboBuscable label="Sprint" value={idSprint} onChange={(v) => setIdSprint(v as number | "")}
          opciones={[{ valor: "", etiqueta: "Todos" }, ...opcionesSprint]} sx={{ minWidth: { xs: "100%", sm: 200 } }} />
        <ComboBuscable label="Release" value={idRelease} onChange={(v) => setIdRelease(v as number | "")}
          opciones={[{ valor: "", etiqueta: "Todos" }, ...opcionesRelease]} sx={{ minWidth: { xs: "100%", sm: 200 } }} />
        <ComboBuscable label="Ingeniero" value={idUsuario} onChange={(v) => setIdUsuario(v as number | "")}
          opciones={[{ valor: "", etiqueta: "Todos" }, ...opcionesUsuario]} sx={{ minWidth: { xs: "100%", sm: 200 } }} />
      </Stack>

      {desde > hasta && <Alert severity="warning">La fecha de inicio no puede ser posterior a la fecha fin.</Alert>}
      {consulta.isLoading && <LinearProgress />}
      {consulta.isError && <Alert severity="error">No se pudo cargar la consulta de costo.</Alert>}
      {consulta.data && consulta.data.minutosSinTarifa > 0 && (
        <Alert severity="warning" sx={{ mb: 1 }}>
          {(consulta.data.minutosSinTarifa / 60).toFixed(1)} h no se pudieron valuar (usuario sin nivel o nivel sin
          tarifa vigente): el costo esta subestimado.
        </Alert>
      )}
      {consulta.data && (
        <Paper variant="outlined">
          <TableContainer>
            <Table size="small">
              <TableHead>
                <TableRow>
                  {conFolio && <TableCell>Folio</TableCell>}
                  <TableCell>{ETIQUETA[consulta.data.agruparPor]}</TableCell>
                  <TableCell align="right">Items</TableCell>
                  <TableCell align="right">Horas</TableCell>
                  <TableCell align="right">Costo</TableCell>
                  <TableCell align="right">% del total</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {consulta.data.filas.length === 0 && (
                  <TableRow>
                    <TableCell colSpan={conFolio ? 6 : 5}>
                      <Typography variant="body2" color="text.secondary" sx={{ py: 2, textAlign: "center" }}>
                        Sin tiempo registrado con esos filtros.
                      </Typography>
                    </TableCell>
                  </TableRow>
                )}
                {consulta.data.filas.map((f) => (
                  <TableRow key={`${f.id ?? "sin"}-${f.nombre}`} hover>
                    {conFolio && <TableCell>{f.folio ?? "-"}</TableCell>}
                    <TableCell>
                      {f.nombre}
                      {f.minutosSinTarifa > 0 && (
                        <Tooltip title={`${(f.minutosSinTarifa / 60).toFixed(1)} h sin tarifa`}>
                          <span> *</span>
                        </Tooltip>
                      )}
                    </TableCell>
                    <TableCell align="right">{f.items}</TableCell>
                    <TableCell align="right">{f.horas.toFixed(1)}</TableCell>
                    <TableCell align="right">{formatearMoneda(f.costo)}</TableCell>
                    <TableCell align="right">{f.porcentajeDelCosto.toFixed(1)}%</TableCell>
                  </TableRow>
                ))}
                {consulta.data.filas.length > 0 && (
                  <TableRow>
                    {conFolio && <TableCell />}
                    <TableCell sx={{ fontWeight: 700 }}>Total</TableCell>
                    <TableCell />
                    <TableCell align="right" sx={{ fontWeight: 700 }}>{consulta.data.horas.toFixed(1)}</TableCell>
                    <TableCell align="right" sx={{ fontWeight: 700 }}>{formatearMoneda(consulta.data.costo)}</TableCell>
                    <TableCell />
                  </TableRow>
                )}
              </TableBody>
            </Table>
          </TableContainer>
        </Paper>
      )}
      <Typography variant="caption" color="text.secondary" sx={{ display: "block", mt: 1 }}>
        Costo del tiempo registrado, filtrado por la fecha del registro y valuado a la tarifa vigente del nivel de
        quien lo capturo. Un mismo item puede aparecer en filas distintas al agrupar por ingeniero.
      </Typography>
    </Box>
  );
}
