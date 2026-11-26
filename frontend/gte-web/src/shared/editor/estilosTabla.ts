import type { SystemStyleObject, Theme } from "@mui/system";

/**
 * Estilos de las tablas del contenido enriquecido. Vive aparte del editor porque lo
 * comparten los dos lados -- el que captura (EditorEnriquecido) y el que solo muestra
 * (ContenidoEnriquecido, la Solicitud de despliegue imprimible) -- y ese segundo lado
 * tambien se usa en las paginas publicas, que no deben arrastrar TipTap solo por unas
 * reglas de CSS.
 */
/**
 * Texto largo sin espacios (rutas, JSON de appsettings, bloques de codigo pegados): sin
 * esto una sola linea ensancha el contenedor y se sale de la pantalla, y en impresion se
 * corta en el borde de la hoja. Los bloques de codigo conservan sus saltos de linea y
 * saltan de renglon en vez de generar scroll horizontal.
 */
export const ESTILOS_TEXTO_LARGO: SystemStyleObject<Theme> = {
  minWidth: 0,
  maxWidth: "100%",
  overflowWrap: "anywhere",
  wordBreak: "break-word",
  "& pre": {
    whiteSpace: "pre-wrap",
    overflowWrap: "anywhere",
    wordBreak: "break-all",
    maxWidth: "100%",
    overflowX: "hidden",
    fontFamily: "Consolas, 'Courier New', monospace",
    fontSize: "0.8125rem",
    bgcolor: "action.hover",
    borderRadius: 1,
    p: 1,
    my: 1,
  },
  "& code": {
    whiteSpace: "pre-wrap",
    overflowWrap: "anywhere",
    wordBreak: "break-all",
    fontFamily: "Consolas, 'Courier New', monospace",
    fontSize: "0.85em",
  },
  "& pre code": { fontSize: "inherit" },
  "& ul, & ol": { pl: 3, my: 0.5 },
  "& h1, & h2, & h3, & h4": { mt: 1.5, mb: 0.5, lineHeight: 1.3 },
  "& h1": { fontSize: "1.25rem" },
  "& h2": { fontSize: "1.1rem" },
  "& h3, & h4": { fontSize: "1rem" },
  "@media print": {
    "& pre, & code": { WebkitPrintColorAdjust: "exact", printColorAdjust: "exact", fontSize: "8.5pt" },
    "& pre": { pageBreakInside: "auto" },
  },
};

export const ESTILOS_TABLA: SystemStyleObject<Theme> = {
  "& table": {
    borderCollapse: "collapse",
    tableLayout: "fixed",
    width: "100%",
    my: 1,
  },
  "& table td, & table th": {
    border: "1px solid",
    borderColor: "divider",
    px: 1,
    py: 0.5,
    verticalAlign: "top",
    position: "relative",
  },
  "& table th": { bgcolor: "action.hover", fontWeight: 700, textAlign: "left" },
  "& table p": { m: 0 },
  "& .tableWrapper": { overflowX: "auto" },
  // Celdas seleccionadas dentro del editor (clase que pone ProseMirror).
  "& .selectedCell:after": {
    content: '""',
    position: "absolute",
    inset: 0,
    bgcolor: "primary.main",
    opacity: 0.12,
    pointerEvents: "none",
  },
  // Manija de ancho de columna del editor redimensionable.
  "& .column-resize-handle": {
    position: "absolute",
    right: -2,
    top: 0,
    bottom: 0,
    width: "4px",
    bgcolor: "primary.main",
    pointerEvents: "none",
  },
};
