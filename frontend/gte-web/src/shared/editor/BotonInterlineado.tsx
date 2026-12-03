import { useState } from "react";
import { IconButton, ListItemIcon, ListItemText, Menu, MenuItem, Tooltip } from "@mui/material";
import FormatLineSpacingIcon from "@mui/icons-material/FormatLineSpacing";
import CheckIcon from "@mui/icons-material/Check";
import { useEditorState, type Editor } from "@tiptap/react";
import { INTERLINEADO_BASE } from "./estilosTabla";
import { OPCIONES_INTERLINEADO } from "./Interlineado";

/**
 * Boton de la barra del editor que cambia el interlineado de los parrafos seleccionados.
 * El editor debe registrar la extension Interlineado.
 */
export function BotonInterlineado({ editor }: { editor: Editor | null }) {
  const [ancla, setAncla] = useState<HTMLElement | null>(null);
  const actual = useEditorState({
    editor,
    selector: ({ editor: instancia }) => {
      if (!instancia) return INTERLINEADO_BASE;
      const tipo = instancia.isActive("heading") ? "heading" : "paragraph";
      return (instancia.getAttributes(tipo).interlineado as string | null) ?? INTERLINEADO_BASE;
    },
  }) ?? INTERLINEADO_BASE;

  const aplicar = (valor: string) => {
    if (valor === INTERLINEADO_BASE) editor?.chain().focus().unsetInterlineado().run();
    else editor?.chain().focus().setInterlineado(valor).run();
    setAncla(null);
  };

  return (
    <>
      <Tooltip title="Interlineado">
        <IconButton size="small" color={actual !== INTERLINEADO_BASE ? "primary" : "default"}
          onClick={(e) => setAncla(e.currentTarget)}>
          <FormatLineSpacingIcon fontSize="small" />
        </IconButton>
      </Tooltip>
      <Menu anchorEl={ancla} open={!!ancla} onClose={() => setAncla(null)}>
        {OPCIONES_INTERLINEADO.map((opcion) => (
          <MenuItem key={opcion.valor} dense selected={opcion.valor === actual}
            onClick={() => aplicar(opcion.valor)}>
            <ListItemIcon>{opcion.valor === actual && <CheckIcon fontSize="small" />}</ListItemIcon>
            <ListItemText>{opcion.etiqueta}</ListItemText>
          </MenuItem>
        ))}
      </Menu>
    </>
  );
}
