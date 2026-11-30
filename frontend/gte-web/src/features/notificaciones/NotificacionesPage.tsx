import { useState } from "react";
import {
  Box, Button, Chip, Divider, List, ListItemButton, ListItemText, Pagination, Stack,
  ToggleButton, ToggleButtonGroup, Typography,
} from "@mui/material";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useNavigate } from "react-router-dom";
import {
  marcarNotificacionLeida, marcarTodasNotificacionesLeidas, obtenerNotificaciones,
} from "../../shared/api/notificaciones";

const TAMANO_PAGINA = 20;

/** Todas las notificaciones del usuario, paginadas; la campana solo muestra las ultimas 5. */
export function NotificacionesPage() {
  const navegar = useNavigate();
  const clienteQuery = useQueryClient();
  const [soloNoLeidas, setSoloNoLeidas] = useState(true);
  const [pagina, setPagina] = useState(1);

  const consulta = useQuery({
    queryKey: ["notificaciones", "lista", soloNoLeidas, pagina],
    queryFn: () => obtenerNotificaciones(soloNoLeidas, pagina, TAMANO_PAGINA),
    placeholderData: (anterior) => anterior,
  });

  const total = consulta.data?.total ?? 0;
  const paginas = Math.max(1, Math.ceil(total / TAMANO_PAGINA));
  const items = consulta.data?.items ?? [];

  const refrescar = () => clienteQuery.invalidateQueries({ queryKey: ["notificaciones"] });

  const abrir = async (idNotificacion: number, leida: boolean, url: string | null) => {
    try {
      if (!leida) await marcarNotificacionLeida(idNotificacion);
    } finally {
      await refrescar();
      if (url) navegar(url);
    }
  };

  const marcarTodas = async () => {
    try {
      await marcarTodasNotificacionesLeidas();
    } finally {
      setPagina(1);
      await refrescar();
    }
  };

  return (
    <Box sx={{ p: { xs: 1.5, sm: 2 } }}>
      <Stack direction={{ xs: "column", sm: "row" }} spacing={1} sx={{ mb: 2, alignItems: { sm: "center" } }}>
        <Typography variant="h5" sx={{ flexGrow: 1 }}>Notificaciones</Typography>
        <ToggleButtonGroup
          size="small"
          exclusive
          value={soloNoLeidas ? "pendientes" : "todas"}
          onChange={(_, valor) => {
            if (valor === null) return;
            setSoloNoLeidas(valor === "pendientes");
            setPagina(1);
          }}
        >
          <ToggleButton value="pendientes">Pendientes</ToggleButton>
          <ToggleButton value="todas">Todas</ToggleButton>
        </ToggleButtonGroup>
        <Button variant="outlined" size="small" onClick={() => void marcarTodas()} disabled={total === 0 || !soloNoLeidas}>
          Marcar todas como leidas
        </Button>
      </Stack>

      <Typography variant="body2" color="text.secondary" sx={{ mb: 1 }}>
        {total} {soloNoLeidas ? "pendientes" : "en total"}
      </Typography>

      {items.length === 0 && !consulta.isLoading && (
        <Typography sx={{ py: 3 }}>
          {soloNoLeidas ? "No tienes notificaciones pendientes." : "Aun no tienes notificaciones."}
        </Typography>
      )}

      <List disablePadding>
        {items.map((n) => (
          <Box key={n.idNotificacion}>
            <ListItemButton onClick={() => void abrir(n.idNotificacion, n.leida, n.url)} sx={{ alignItems: "flex-start" }}>
              <ListItemText
                primary={n.titulo}
                secondary={
                  <>
                    {n.mensaje}
                    <Typography component="span" variant="caption" sx={{ display: "block" }} color="text.secondary">
                      {new Date(n.fechaRegistro).toLocaleString()}
                    </Typography>
                  </>
                }
                slotProps={{ primary: { sx: { fontWeight: n.leida ? 400 : 600 } } }}
              />
              {!n.leida && <Chip size="small" color="error" label="Nueva" sx={{ ml: 1 }} />}
            </ListItemButton>
            <Divider component="li" />
          </Box>
        ))}
      </List>

      {paginas > 1 && (
        <Stack sx={{ alignItems: "center", mt: 2 }}>
          <Pagination count={paginas} page={pagina} onChange={(_, p) => setPagina(p)} />
        </Stack>
      )}
    </Box>
  );
}
