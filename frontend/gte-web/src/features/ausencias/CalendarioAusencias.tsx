import { useMemo, useState } from "react";
import { Alert, Box, Button, IconButton, Paper, Stack, Tooltip, Typography, useTheme } from "@mui/material";
import ChevronLeftIcon from "@mui/icons-material/ChevronLeft";
import ChevronRightIcon from "@mui/icons-material/ChevronRight";
import { useQuery } from "@tanstack/react-query";
import { ComboBuscableMultiple } from "../../shared/components/ComboBuscable";
import {
  colorEstatusAusencia, ESTATUS_AUSENCIA, obtenerBandejaAusencias, obtenerMisAusencias,
  type Ausencia,
} from "../../shared/api/ausencias";

/**
 * Calendario mensual de ausencias con el mismo trazo que el diagrama de Gantt de reportes:
 * una fila por persona y una barra por ausencia posicionada en porcentaje sobre el eje de
 * dias. Quien tiene ADM.Ausencias ve a todo el equipo; los demas ven solo las suyas.
 */

const ANCHO_ETIQUETA = 200;
const ANCHO_DIA = 34;
const ALTO_FILA = 40;
const ALTO_BARRA = 22;
const ALTO_MAXIMO = 560;

const NOMBRES_DIA = ["D", "L", "M", "M", "J", "V", "S"];

interface Props {
  puedeVerTodos: boolean;
  estatusCatalogo: { id: number; nombre: string }[];
}

function aClave(fecha: Date): string {
  const mes = String(fecha.getMonth() + 1).padStart(2, "0");
  const dia = String(fecha.getDate()).padStart(2, "0");
  return `${fecha.getFullYear()}-${mes}-${dia}`;
}

/** Dia del mes (1-based) de una fecha yyyy-MM-dd, sin pasar por UTC. */
function diaDe(iso: string): number {
  return Number(iso.slice(8, 10));
}

function formatear(iso: string): string {
  return new Date(`${iso.slice(0, 10)}T00:00:00`).toLocaleDateString("es-MX", {
    day: "2-digit", month: "short", year: "numeric",
  });
}

export function CalendarioAusencias({ puedeVerTodos, estatusCatalogo }: Props) {
  const tema = useTheme();
  const [mes, setMes] = useState(() => {
    const hoy = new Date();
    return new Date(hoy.getFullYear(), hoy.getMonth(), 1);
  });
  // Por defecto lo vigente: Solicitada y Aprobada (rechazadas y canceladas no ocupan calendario).
  const [estatus, setEstatus] = useState<number[]>([ESTATUS_AUSENCIA.solicitada, ESTATUS_AUSENCIA.aprobada]);

  const diasMes = new Date(mes.getFullYear(), mes.getMonth() + 1, 0).getDate();
  const primero = aClave(mes);
  const ultimo = aClave(new Date(mes.getFullYear(), mes.getMonth(), diasMes));
  const hoy = aClave(new Date());
  const esMesActual = hoy.slice(0, 7) === primero.slice(0, 7);

  const consulta = useQuery({
    queryKey: ["calendario-ausencias", puedeVerTodos, primero, estatus],
    queryFn: async (): Promise<Ausencia[]> => {
      if (puedeVerTodos) {
        const pagina = await obtenerBandejaAusencias({
          estatus, desde: primero, hasta: ultimo, pageSize: 200, ordenarPor: "usuario",
        });
        return pagina.items;
      }
      const propias = await obtenerMisAusencias(estatus);
      return propias.filter((a) => a.fechaFin.slice(0, 10) >= primero && a.fechaInicio.slice(0, 10) <= ultimo);
    },
    placeholderData: (anterior) => anterior,
  });

  const personas = useMemo(() => {
    const mapa = new Map<number, { nombre: string; ausencias: Ausencia[] }>();
    for (const a of consulta.data ?? []) {
      const entrada = mapa.get(a.idUsuario) ?? { nombre: a.usuario, ausencias: [] };
      entrada.ausencias.push(a);
      mapa.set(a.idUsuario, entrada);
    }
    return [...mapa.values()].sort((x, y) => x.nombre.localeCompare(y.nombre, "es"));
  }, [consulta.data]);

  const dias = useMemo(() => Array.from({ length: diasMes }, (_, i) => {
    const fecha = new Date(mes.getFullYear(), mes.getMonth(), i + 1);
    return { numero: i + 1, semana: fecha.getDay(), clave: aClave(fecha) };
  }), [mes, diasMes]);

  const colorBarra = (idEstatus: number): string => {
    const clave = colorEstatusAusencia(idEstatus);
    return clave === "default"
      ? tema.palette.grey[tema.palette.mode === "dark" ? 600 : 500]
      : tema.palette[clave].main;
  };

  const mover = (delta: number) => setMes((m) => new Date(m.getFullYear(), m.getMonth() + delta, 1));
  const titulo = mes.toLocaleDateString("es-MX", { month: "long", year: "numeric" });

  return (
    <>
      <Stack direction={{ xs: "column", md: "row" }} spacing={2} sx={{ mb: 2, alignItems: { md: "center" } }}>
        <Stack direction="row" spacing={1} sx={{ alignItems: "center" }}>
          <IconButton onClick={() => mover(-1)} aria-label="Mes anterior" sx={{ width: 44, height: 44 }}>
            <ChevronLeftIcon />
          </IconButton>
          <Typography variant="h6" sx={{ minWidth: 170, textAlign: "center", textTransform: "capitalize" }}>
            {titulo}
          </Typography>
          <IconButton onClick={() => mover(1)} aria-label="Mes siguiente" sx={{ width: 44, height: 44 }}>
            <ChevronRightIcon />
          </IconButton>
          <Button size="small" onClick={() => setMes(new Date(new Date().getFullYear(), new Date().getMonth(), 1))}>
            Hoy
          </Button>
        </Stack>
        <ComboBuscableMultiple
          label="Estatus"
          opciones={[
            { valor: -1, etiqueta: "Todas" },
            ...estatusCatalogo.map((e) => ({ valor: e.id, etiqueta: e.nombre })),
          ]}
          value={estatus}
          onChange={(valores) => setEstatus(valores.map(Number))}
          resumenSimple
          sx={{ minWidth: { xs: "100%", sm: 240 } }}
        />
      </Stack>

      {consulta.isError && <Alert severity="error" sx={{ mb: 2 }}>{(consulta.error as Error).message}</Alert>}
      {consulta.data && consulta.data.length >= 200 && puedeVerTodos && (
        <Alert severity="info" sx={{ mb: 2 }}>
          Se muestran las primeras 200 ausencias del mes; filtra por estatus para acotar.
        </Alert>
      )}

      <Paper variant="outlined" sx={{ maxHeight: ALTO_MAXIMO, overflow: "auto" }}>
        <Box sx={{ minWidth: ANCHO_ETIQUETA + diasMes * ANCHO_DIA, position: "relative" }}>
          {/* Encabezado de dias, pegado arriba al recorrer en vertical. */}
          <Box sx={{
            display: "flex", position: "sticky", top: 0, zIndex: 3,
            bgcolor: "background.paper", borderBottom: 1, borderColor: "divider",
          }}>
            <Box sx={{
              width: ANCHO_ETIQUETA, flexShrink: 0, position: "sticky", left: 0, zIndex: 4,
              bgcolor: "background.paper", borderRight: 1, borderColor: "divider", px: 1, py: 0.75,
            }}>
              <Typography variant="caption" sx={{ fontWeight: 700 }}>Persona</Typography>
            </Box>
            <Box sx={{ flex: 1, display: "flex" }}>
              {dias.map((d) => (
                <Box key={d.clave} sx={{
                  flex: 1, textAlign: "center", py: 0.25,
                  bgcolor: d.clave === hoy ? "action.selected" : d.semana === 0 || d.semana === 6 ? "action.hover" : undefined,
                }}>
                  <Typography variant="caption" color="text.secondary" sx={{ display: "block", fontSize: 10, lineHeight: "14px" }}>
                    {NOMBRES_DIA[d.semana]}
                  </Typography>
                  <Typography variant="caption" sx={{ display: "block", fontSize: 11, fontWeight: d.clave === hoy ? 700 : 400 }}>
                    {d.numero}
                  </Typography>
                </Box>
              ))}
            </Box>
          </Box>

          {personas.length === 0 && (
            <Typography color="text.secondary" sx={{ py: 4, textAlign: "center" }}>
              No hay ausencias en este mes con ese filtro.
            </Typography>
          )}

          {personas.length > 0 && (
            <Box sx={{ position: "relative" }}>
              {/* Rejilla de dias: una capa para todo el cuerpo (fines de semana y hoy). */}
              <Box sx={{
                position: "absolute", top: 0, bottom: 0, left: `${ANCHO_ETIQUETA}px`, right: 0,
                display: "flex", pointerEvents: "none", zIndex: 0,
              }}>
                {dias.map((d) => (
                  <Box key={d.clave} sx={{
                    flex: 1, borderLeft: 1, borderColor: "divider",
                    bgcolor: d.clave === hoy ? "action.selected" : d.semana === 0 || d.semana === 6 ? "action.hover" : undefined,
                  }} />
                ))}
              </Box>

              {personas.map((persona) => (
                <Box key={persona.nombre} sx={{
                  display: "flex", height: ALTO_FILA, position: "relative", zIndex: 1,
                  borderBottom: 1, borderColor: "divider",
                }}>
                  <Box sx={{
                    width: ANCHO_ETIQUETA, flexShrink: 0, position: "sticky", left: 0, zIndex: 2, minWidth: 0,
                    bgcolor: "background.paper", borderRight: 1, borderColor: "divider", px: 1,
                    display: "flex", alignItems: "center",
                  }}>
                    <Typography variant="body2" sx={{ fontWeight: 600 }} noWrap title={persona.nombre}>
                      {persona.nombre}
                    </Typography>
                  </Box>
                  <Box sx={{ flex: 1, position: "relative", minWidth: 0 }}>
                    {persona.ausencias.map((a) => {
                      const ini = a.fechaInicio.slice(0, 10);
                      const fin = a.fechaFin.slice(0, 10);
                      const recortadaIzq = ini < primero;
                      const recortadaDer = fin > ultimo;
                      const dIni = recortadaIzq ? 1 : diaDe(ini);
                      const dFin = recortadaDer ? diasMes : diaDe(fin);
                      const color = colorBarra(a.idEstatus);
                      return (
                        <Tooltip key={a.idAusencia} placement="top" arrow title={
                          <Box sx={{ maxWidth: 300 }}>
                            <Typography variant="caption" sx={{ display: "block", fontWeight: 700 }}>
                              {a.usuario} - {a.tipo}
                            </Typography>
                            <Typography variant="caption" sx={{ display: "block" }}>
                              {formatear(ini)} al {formatear(fin)} ({a.diasNaturales} d)
                            </Typography>
                            <Typography variant="caption" sx={{ display: "block" }}>Estatus: {a.estatus}</Typography>
                            {a.motivo && (
                              <Typography variant="caption" sx={{ display: "block", mt: 0.5 }}>{a.motivo}</Typography>
                            )}
                          </Box>
                        }>
                          <Box sx={{
                            position: "absolute",
                            left: `${((dIni - 1) / diasMes) * 100}%`,
                            width: `${((dFin - dIni + 1) / diasMes) * 100}%`,
                            top: (ALTO_FILA - ALTO_BARRA) / 2, height: ALTO_BARRA, bgcolor: color,
                            display: "flex", alignItems: "center", overflow: "hidden", cursor: "default",
                            borderTopLeftRadius: recortadaIzq ? 0 : 4, borderBottomLeftRadius: recortadaIzq ? 0 : 4,
                            borderTopRightRadius: recortadaDer ? 0 : 4, borderBottomRightRadius: recortadaDer ? 0 : 4,
                          }}>
                            <Typography sx={{
                              fontSize: 11, fontWeight: 600, px: 0.75, whiteSpace: "nowrap",
                              color: tema.palette.getContrastText(color),
                            }}>
                              {a.tipo}
                            </Typography>
                          </Box>
                        </Tooltip>
                      );
                    })}
                  </Box>
                </Box>
              ))}
            </Box>
          )}
        </Box>
      </Paper>

      <Stack direction="row" spacing={2} useFlexGap sx={{ mt: 1.5, flexWrap: "wrap", gap: 1, alignItems: "center" }}>
        {[
          { id: ESTATUS_AUSENCIA.solicitada, nombre: "Solicitada" },
          { id: ESTATUS_AUSENCIA.aprobada, nombre: "Aprobada" },
          { id: ESTATUS_AUSENCIA.rechazada, nombre: "Rechazada" },
          { id: ESTATUS_AUSENCIA.cancelada, nombre: "Cancelada" },
        ].map((e) => (
          <Stack key={e.id} direction="row" spacing={0.5} sx={{ alignItems: "center" }}>
            <Box sx={{ width: 14, height: 10, borderRadius: 0.5, bgcolor: colorBarra(e.id) }} />
            <Typography variant="caption" color="text.secondary">{e.nombre}</Typography>
          </Stack>
        ))}
        {esMesActual && (
          <Typography variant="caption" color="text.secondary">Columna resaltada = hoy</Typography>
        )}
      </Stack>
    </>
  );
}
