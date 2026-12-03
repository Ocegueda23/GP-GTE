import { useState, type ChangeEvent } from "react";
import { Box, Button, IconButton, Popover, Stack, Tooltip, Typography } from "@mui/material";
import FormatColorTextIcon from "@mui/icons-material/FormatColorText";
import { useEditorState, type Editor } from "@tiptap/react";

/**
 * Colores de la paleta rapida: tonos oscuros a proposito, que se leen sobre fondo
 * blanco y siguen distinguibles en una impresion en blanco y negro.
 */
const PALETA: { color: string; nombre: string }[] = [
  { color: "#000000", nombre: "Negro" },
  { color: "#616161", nombre: "Gris" },
  { color: "#c62828", nombre: "Rojo" },
  { color: "#ef6c00", nombre: "Naranja" },
  { color: "#f9a825", nombre: "Amarillo" },
  { color: "#2e7d32", nombre: "Verde" },
  { color: "#1565c0", nombre: "Azul" },
  { color: "#6a1b9a", nombre: "Morado" },
];

/**
 * El sanitizador del backend guarda el color como rgba(r, g, b, 1); al reabrir el contenido
 * se pasa a hexadecimal para marcar la muestra de la paleta y alimentar el selector nativo,
 * que solo acepta #rrggbb.
 */
function aHex(color: string): string {
  const rgb = /^rgba?\((\d+),\s*(\d+),\s*(\d+)/i.exec(color);
  if (!rgb) return color.toLowerCase();
  return "#" + rgb.slice(1, 4).map((n) => Number(n).toString(16).padStart(2, "0")).join("");
}

/**
 * Boton de la barra del editor para el color de la letra: paleta rapida, un selector libre
 * (el nativo del navegador) y "Automatico", que quita el color y deja el del tema. El editor
 * debe registrar la extension Color sobre textStyle.
 */
export function BotonColorLetra({ editor }: { editor: Editor | null }) {
  const [ancla, setAncla] = useState<HTMLElement | null>(null);
  const actual = aHex(useEditorState({
    editor,
    selector: ({ editor: instancia }) =>
      (instancia?.getAttributes("textStyle").color as string | undefined) ?? "",
  }) ?? "");

  const aplicar = (color: string) => {
    editor?.chain().focus().setColor(color).run();
    setAncla(null);
  };
  const quitar = () => {
    editor?.chain().focus().unsetColor().run();
    setAncla(null);
  };

  return (
    <>
      <Tooltip title="Color de letra">
        <IconButton size="small" onClick={(e) => setAncla(e.currentTarget)}>
          <FormatColorTextIcon fontSize="small" sx={{ color: actual || undefined }} />
        </IconButton>
      </Tooltip>
      <Popover open={!!ancla} anchorEl={ancla} onClose={() => setAncla(null)}
        anchorOrigin={{ vertical: "bottom", horizontal: "left" }}>
        <Box sx={{ p: 1.5, width: 196 }}>
          <Stack direction="row" sx={{ flexWrap: "wrap", gap: 0.75 }}>
            {PALETA.map((opcion) => (
              <Tooltip key={opcion.color} title={opcion.nombre}>
                <Box component="button" type="button" aria-label={opcion.nombre}
                  onClick={() => aplicar(opcion.color)}
                  sx={{
                    width: 28, height: 28, p: 0, cursor: "pointer", borderRadius: 0.5,
                    bgcolor: opcion.color, border: "2px solid",
                    borderColor: actual === opcion.color ? "primary.main" : "divider",
                  }} />
              </Tooltip>
            ))}
          </Stack>
          <Stack direction="row" spacing={1} sx={{ alignItems: "center", mt: 1.5 }}>
            {/* Selector libre: aplica sin devolver el foco al editor, porque eso cerraria
                el selector nativo del navegador mientras se arrastra. La seleccion del
                editor se conserva aunque pierda el foco. */}
            <Box component="input" type="color" aria-label="Otro color"
              value={/^#[0-9a-f]{6}$/i.test(actual) ? actual : "#000000"}
              onChange={(e: ChangeEvent<HTMLInputElement>) =>
                editor?.chain().setColor(e.target.value).run()}
              sx={{ width: 36, height: 28, p: 0, border: 0, bgcolor: "transparent", cursor: "pointer" }} />
            <Typography variant="body2" color="text.secondary">Otro color</Typography>
          </Stack>
          <Button size="small" fullWidth sx={{ mt: 1 }} onClick={quitar}>Automatico</Button>
        </Box>
      </Popover>
    </>
  );
}
