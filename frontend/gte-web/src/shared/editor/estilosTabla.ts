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
/**
 * Interlineado base de todo el contenido enriquecido, en editor, vista e impresion. Es el
 * minimo que no encima renglones: con 1 exacto la tilde de una mayuscula (E, A) puede
 * tocar el descendente de la linea de arriba (g, p, y). Vive aqui y no en Interlineado.ts
 * para que la vista publica no arrastre TipTap por una constante.
 */
export const INTERLINEADO_BASE = "1.15";

/**
 * Parrafos compactos, iguales en el editor y en la vista: interlineado minimo y sin
 * margen entre parrafos (el navegador pone 1em arriba y abajo de cada <p>, y la vista
 * agregaba otro tanto entre parrafos), para aprovechar la pantalla y no gastar hojas al
 * imprimir. Quien quiera mas aire lo pide por parrafo con el boton de interlineado.
 *
 * El editor guarda un renglon vacio como "<p></p>": sin margenes ese <p> mediria cero y
 * la linea en blanco que se ve al capturar desapareceria en la vista. El espacio duro lo
 * mantiene de un renglon de alto (dentro del editor no aplica: ProseMirror ya le pone un
 * <br>, asi que no esta :empty).
 */
export const ESTILOS_PARRAFOS: SystemStyleObject<Theme> = {
  lineHeight: INTERLINEADO_BASE,
  "& p": { m: 0 },
  "& p:empty::after": { content: '"\\00a0"' },
};

/**
 * Lista con casillas (TaskList de TipTap: ul[data-type=taskList] > li > label + div). La
 * casilla va a la izquierda, alineada al primer renglon del texto, sin la vineta ni la
 * sangria de las listas normales.
 */
export const ESTILOS_CASILLAS: SystemStyleObject<Theme> = {
  "& ul[data-type='taskList']": { listStyle: "none", pl: 0.5 },
  "& ul[data-type='taskList'] li": { display: "flex", alignItems: "flex-start", gap: 0.75 },
  "& ul[data-type='taskList'] li > label": {
    flex: "0 0 auto", display: "flex", alignItems: "center", userSelect: "none",
    height: `${INTERLINEADO_BASE}em`,
  },
  "& ul[data-type='taskList'] li > label input": { m: 0, cursor: "pointer" },
  "& ul[data-type='taskList'] li > div": { flex: "1 1 auto", minWidth: 0 },
  "@media print": {
    "& ul[data-type='taskList'] input": { WebkitPrintColorAdjust: "exact", printColorAdjust: "exact" },
  },
};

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
  "& ul, & ol": { pl: 3, my: 0.25 },
  "& h1, & h2, & h3, & h4": { mt: 1, mb: 0.25, lineHeight: 1.2 },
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
