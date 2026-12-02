import { useEffect, useState } from "react";
import {
  Alert, Box, Button, Checkbox, Dialog, DialogActions, DialogContent, DialogTitle, Divider,
  FormControlLabel, IconButton, MenuItem, Stack, TextField, Typography,
} from "@mui/material";
import EditIcon from "@mui/icons-material/Edit";
import DeleteIcon from "@mui/icons-material/Delete";
import {
  administrarRelease, asignarLider, corregirDespliegue, eliminarDespliegue, eliminarRelease,
} from "../../shared/api/entregas";
import type { MatrizAmbiente, ReleaseDetalle } from "../../shared/api/entregas";

type Manejar = (accion: () => Promise<{ mensaje: string }>, respaldo: string) => Promise<void>;

interface Props {
  abierto: boolean;
  onClose: () => void;
  release: ReleaseDetalle;
  usuarios: { id: number; nombre: string }[];
  estatus: { id: number; nombre: string }[];
  ambientes: MatrizAmbiente[];
  manejar: Manejar;
  onEliminado: () => void;
}

/**
 * Administracion de un release (permiso REL.Administrador): cambiar estatus, version y
 * lider, corregir o borrar despliegues, cancelar y, solo En Preparacion, eliminarlo de la
 * base. Todo ajuste pide motivo y queda en la bitacora del release.
 */
export function ModalAdministrarRelease({
  abierto, onClose, release: r, usuarios, estatus, ambientes, manejar, onEliminado,
}: Props) {
  const [version, setVersion] = useState(r.version);
  const [idEstatus, setIdEstatus] = useState<number>(r.idEstatus);
  const [idLider, setIdLider] = useState<number | "">(r.idLiderAsignado ?? "");
  const [motivo, setMotivo] = useState("");
  const [edicion, setEdicion] = useState<number | null>(null);
  const [fAmbiente, setFAmbiente] = useState<number | "">("");
  const [fFecha, setFFecha] = useState("");
  const [fBitacora, setFBitacora] = useState("");
  const [fRollback, setFRollback] = useState(false);
  const [fExitoso, setFExitoso] = useState(true);
  const [confirmarBorrado, setConfirmarBorrado] = useState(false);

  useEffect(() => {
    if (abierto) {
      setVersion(r.version); setIdEstatus(r.idEstatus); setIdLider(r.idLiderAsignado ?? "");
      setMotivo(""); setEdicion(null); setConfirmarBorrado(false);
    }
  }, [abierto, r.version, r.idEstatus, r.idLiderAsignado]);

  // Todos los ambientes, como en Registrar despliegue: claveProyecto de la matriz es el
  // proyecto del ultimo despliegue, no el dueno del ambiente, y filtrar por el vaciaba la lista.
  const ambientesProyecto = ambientes;
  const motivoOk = motivo.trim().length > 0;
  const hayCambios = version.trim() !== r.version || idEstatus !== r.idEstatus;
  const cambioLider = (idLider === "" ? null : idLider) !== r.idLiderAsignado;

  const guardar = () => manejar(async () => {
    if (hayCambios) {
      await administrarRelease(r.idRelease, {
        version: version.trim() !== r.version ? version.trim() : undefined,
        idEstatus: idEstatus !== r.idEstatus ? idEstatus : undefined,
        motivo: motivo.trim(),
      });
    }
    if (cambioLider) {
      await asignarLider(r.idRelease, idLider === "" ? null : idLider);
    }
    setMotivo("");
    return { mensaje: "Release actualizado." };
  }, "No se pudo actualizar el release.");

  const editar = (d: ReleaseDetalle["despliegues"][number]) => {
    setEdicion(d.idDespliegue);
    setFAmbiente(ambientesProyecto.find((a) => a.ambiente === d.ambiente)?.idAmbiente ?? "");
    setFFecha(d.fechaInicio.slice(0, 16));
    setFBitacora(d.bitacora ?? "");
    setFRollback(d.esRollback);
    setFExitoso(d.estatus !== "Fallido");
  };

  const guardarDespliegue = () => manejar(async () => {
    await corregirDespliegue(r.idRelease, edicion!, {
      idAmbiente: Number(fAmbiente), fechaDespliegue: fFecha, bitacora: fBitacora.trim() || null,
      esRollback: fRollback, exitoso: fExitoso, motivo: motivo.trim(),
    });
    setEdicion(null);
    return { mensaje: "Despliegue corregido." };
  }, "No se pudo corregir el despliegue.");

  return (
    <Dialog open={abierto} onClose={onClose} fullWidth maxWidth="md">
      <DialogTitle>Administrar release {r.folio ?? r.version}</DialogTitle>
      <DialogContent sx={{ display: "flex", flexDirection: "column", gap: 2, pt: "12px !important" }}>
        <Alert severity="warning">
          Los cambios de esta ventana se aplican directo, sin pasar por el flujo normal de
          aprobacion. Requieren un motivo y quedan en la bitacora.
        </Alert>

        <TextField label="Motivo del ajuste" required multiline minRows={2} value={motivo}
          onChange={(e) => setMotivo(e.target.value)} slotProps={{ htmlInput: { maxLength: 500 } }} />

        <Stack direction={{ xs: "column", sm: "row" }} spacing={2}>
          <TextField label="Version" value={version} onChange={(e) => setVersion(e.target.value)}
            sx={{ flex: 1 }} />
          <TextField select label="Estatus" value={idEstatus}
            onChange={(e) => setIdEstatus(Number(e.target.value))} sx={{ flex: 1 }}>
            {estatus.map((e) => <MenuItem key={e.id} value={e.id}>{e.nombre}</MenuItem>)}
          </TextField>
          <TextField select label="Lider" value={idLider}
            onChange={(e) => setIdLider(e.target.value === "" ? "" : Number(e.target.value))}
            sx={{ flex: 1 }}>
            <MenuItem value="">Sin lider</MenuItem>
            {usuarios.map((u) => <MenuItem key={u.id} value={u.id}>{u.nombre}</MenuItem>)}
          </TextField>
        </Stack>
        <Box sx={{ display: "flex", gap: 1, flexWrap: "wrap" }}>
          <Button variant="contained"
            disabled={!(hayCambios || cambioLider) || (hayCambios && !motivoOk)} onClick={guardar}>
            Guardar cambios
          </Button>
          {r.idEstatus !== 6 && (
            <Button color="warning" variant="outlined" disabled={!motivoOk}
              onClick={() => manejar(async () => {
                await administrarRelease(r.idRelease, { idEstatus: 6, motivo: motivo.trim() });
                return { mensaje: "Release cancelado." };
              }, "No se pudo cancelar el release.")}>
              Cancelar release
            </Button>
          )}
        </Box>

        <Divider />
        <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>
          Despliegues ({r.despliegues.length})
        </Typography>
        {r.despliegues.length === 0 && (
          <Typography variant="body2" color="text.secondary">Sin despliegues registrados.</Typography>
        )}
        {r.despliegues.map((d) => (
          <Box key={d.idDespliegue} sx={{ border: 1, borderColor: "divider", borderRadius: 1, p: 1 }}>
            {edicion === d.idDespliegue ? (
              <Stack spacing={1.5}>
                <Stack direction={{ xs: "column", sm: "row" }} spacing={1.5}>
                  <TextField select label="Ambiente" value={fAmbiente} sx={{ flex: 1 }}
                    onChange={(e) => setFAmbiente(Number(e.target.value))}>
                    {ambientesProyecto.map((a) => (
                      <MenuItem key={a.idAmbiente} value={a.idAmbiente}>{a.ambiente}</MenuItem>))}
                  </TextField>
                  <TextField label="Fecha" type="datetime-local" value={fFecha} sx={{ flex: 1 }}
                    onChange={(e) => setFFecha(e.target.value)} slotProps={{ inputLabel: { shrink: true } }} />
                </Stack>
                <TextField label="Bitacora" multiline minRows={2} value={fBitacora}
                  onChange={(e) => setFBitacora(e.target.value)} />
                <Box>
                  <FormControlLabel label="Es rollback"
                    control={<Checkbox checked={fRollback} onChange={(e) => setFRollback(e.target.checked)} />} />
                  <FormControlLabel label="Exitoso"
                    control={<Checkbox checked={fExitoso} onChange={(e) => setFExitoso(e.target.checked)} />} />
                </Box>
                <Box sx={{ display: "flex", gap: 1 }}>
                  <Button variant="contained" size="small" onClick={guardarDespliegue}
                    disabled={!motivoOk || fAmbiente === "" || !fFecha}>Guardar despliegue</Button>
                  <Button size="small" onClick={() => setEdicion(null)}>Cancelar edicion</Button>
                </Box>
              </Stack>
            ) : (
              <Box sx={{ display: "flex", alignItems: "center", gap: 1 }}>
                <Box sx={{ flex: 1, minWidth: 0 }}>
                  <Typography variant="body2" sx={{ fontWeight: 600 }}>
                    {d.ambiente}{d.esRollback ? " (rollback)" : ""} - {d.estatus}
                  </Typography>
                  <Typography variant="caption" color="text.secondary">
                    {d.fechaInicio.replace("T", " ").slice(0, 16)}{d.ejecutor ? ` - ${d.ejecutor}` : ""}
                  </Typography>
                </Box>
                <IconButton aria-label="Corregir despliegue" onClick={() => editar(d)}
                  sx={{ width: 44, height: 44 }}><EditIcon fontSize="small" /></IconButton>
                <IconButton aria-label="Eliminar despliegue" color="error" disabled={!motivoOk}
                  sx={{ width: 44, height: 44 }}
                  onClick={() => manejar(async () => {
                    await eliminarDespliegue(r.idRelease, d.idDespliegue, motivo.trim());
                    return { mensaje: "Despliegue eliminado." };
                  }, "No se pudo eliminar el despliegue.")}>
                  <DeleteIcon fontSize="small" />
                </IconButton>
              </Box>
            )}
          </Box>
        ))}
        {r.despliegues.length > 0 && !motivoOk && (
          <Typography variant="caption" color="text.secondary">
            Escribe el motivo para poder corregir o eliminar despliegues.
          </Typography>
        )}

        {r.idEstatus === 1 && (
          <>
            <Divider />
            <Typography variant="subtitle2" color="error" sx={{ fontWeight: 700 }}>
              Zona de peligro
            </Typography>
            <Typography variant="body2">
              El release esta En Preparacion: puedes borrarlo por completo de la base. Se
              eliminan sus artefactos, respaldos y despliegues; el contenido (work items) queda
              libre de release. No se puede deshacer.
            </Typography>
            {confirmarBorrado ? (
              <Box sx={{ display: "flex", gap: 1 }}>
                <Button color="error" variant="contained"
                  onClick={() => manejar(async () => {
                    await eliminarRelease(r.idRelease);
                    onEliminado();
                    return { mensaje: "Release eliminado." };
                  }, "No se pudo eliminar el release.")}>
                  Si, eliminar definitivamente
                </Button>
                <Button onClick={() => setConfirmarBorrado(false)}>No</Button>
              </Box>
            ) : (
              <Box>
                <Button color="error" variant="outlined" onClick={() => setConfirmarBorrado(true)}>
                  Eliminar release de la base
                </Button>
              </Box>
            )}
          </>
        )}
      </DialogContent>
      <DialogActions><Button onClick={onClose}>Cerrar</Button></DialogActions>
    </Dialog>
  );
}
