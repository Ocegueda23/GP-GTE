import { Extension } from "@tiptap/core";
import { INTERLINEADO_BASE } from "./estilosTabla";

declare module "@tiptap/core" {
  interface Commands<ReturnType> {
    interlineado: {
      setInterlineado: (valor: string) => ReturnType;
      unsetInterlineado: () => ReturnType;
    };
  }
}

/** Opciones del selector: el valor va directo a `line-height`; la base no se escribe en el HTML. */
export const OPCIONES_INTERLINEADO: { valor: string; etiqueta: string }[] = [
  { valor: INTERLINEADO_BASE, etiqueta: "Sencillo" },
  { valor: "1.5", etiqueta: "1.5" },
  { valor: "2", etiqueta: "Doble" },
];

const TIPOS = ["paragraph", "heading"];
const VALORES_EXTRA = new Set(OPCIONES_INTERLINEADO.map((o) => o.valor).filter((v) => v !== INTERLINEADO_BASE));

/**
 * Interlineado por parrafo (style="line-height: ..." en el <p>/<h*>). Va sobre el bloque y
 * no sobre la marca textStyle, como hace FontSize: un line-height en un <span> no puede
 * achicar el renglon por debajo del que fija su parrafo.
 *
 * Al leer HTML solo se reconocen los valores del selector: lo que trae pegado Word
 * (line-height: 107%, normal...) se descarta y el parrafo vuelve a la base compacta.
 */
export const Interlineado = Extension.create({
  name: "interlineado",

  addGlobalAttributes() {
    return [{
      types: TIPOS,
      attributes: {
        interlineado: {
          default: null,
          parseHTML: (elemento: HTMLElement) => {
            const valor = elemento.style.lineHeight;
            return VALORES_EXTRA.has(valor) ? valor : null;
          },
          renderHTML: (atributos: { interlineado?: string | null }) => {
            if (!atributos.interlineado) return {};
            return { style: `line-height: ${atributos.interlineado}` };
          },
        },
      },
    }];
  },

  addCommands() {
    return {
      setInterlineado: (valor: string) => ({ commands }) => {
        const nuevo = VALORES_EXTRA.has(valor) ? valor : null;
        return TIPOS.map((tipo) => commands.updateAttributes(tipo, { interlineado: nuevo }))
          .some(Boolean);
      },
      unsetInterlineado: () => ({ commands }) =>
        TIPOS.map((tipo) => commands.resetAttributes(tipo, "interlineado")).some(Boolean),
    };
  },
});
