import { forwardRef, useCallback, useEffect, useImperativeHandle, useState } from "react";
import { Box, Button, IconButton, List, ListItemButton, ListItemText, Paper, Stack, Tooltip } from "@mui/material";
import FormatBoldIcon from "@mui/icons-material/FormatBold";
import FormatItalicIcon from "@mui/icons-material/FormatItalic";
import FormatListBulletedIcon from "@mui/icons-material/FormatListBulleted";
import ChecklistIcon from "@mui/icons-material/Checklist";
import { EditorContent, ReactRenderer, useEditor, useEditorState } from "@tiptap/react";
import StarterKit from "@tiptap/starter-kit";
import Placeholder from "@tiptap/extension-placeholder";
import Mention from "@tiptap/extension-mention";
import { Color, TextStyle } from "@tiptap/extension-text-style";
import { TaskItem, TaskList } from "@tiptap/extension-list";
import type { SuggestionKeyDownProps, SuggestionProps } from "@tiptap/suggestion";
import { useQueryClient } from "@tanstack/react-query";
import { subirArchivo } from "../../shared/api/archivos";
import { ImagenProtegida } from "../../shared/editor/ImagenProtegida";
import { Interlineado } from "../../shared/editor/Interlineado";
import { BotonInterlineado } from "../../shared/editor/BotonInterlineado";
import { BotonColorLetra } from "../../shared/editor/BotonColorLetra";
import { ESTILOS_CASILLAS, ESTILOS_PARRAFOS } from "../../shared/editor/estilosTabla";
import type { CatalogoItem } from "../../shared/api/workitems";

interface ItemMencion {
  id: string;
  label: string;
}

interface ListaMencionesProps {
  items: ItemMencion[];
  command: (item: ItemMencion) => void;
}

interface ListaMencionesHandle {
  onKeyDown: (props: SuggestionKeyDownProps) => boolean;
}

/** Popup de sugerencias de @mencion; posicionado por el mount() que ya trae @tiptap/suggestion v3. */
const ListaMenciones = forwardRef<ListaMencionesHandle, ListaMencionesProps>(function ListaMenciones(
  { items, command },
  ref,
) {
  const [indice, setIndice] = useState(0);
  useEffect(() => setIndice(0), [items]);

  useImperativeHandle(ref, () => ({
    onKeyDown: ({ event }) => {
      if (items.length === 0) return false;
      if (event.key === "ArrowDown") {
        setIndice((i) => (i + 1) % items.length);
        return true;
      }
      if (event.key === "ArrowUp") {
        setIndice((i) => (i - 1 + items.length) % items.length);
        return true;
      }
      if (event.key === "Enter") {
        command(items[indice]);
        return true;
      }
      return false;
    },
  }), [items, indice, command]);

  if (items.length === 0) return null;

  return (
    <Paper variant="outlined" sx={{ maxHeight: 220, overflowY: "auto", minWidth: 180 }}>
      <List dense disablePadding>
        {items.map((item, i) => (
          <ListItemButton key={item.id} selected={i === indice} onClick={() => command(item)}>
            <ListItemText primary={item.label} />
          </ListItemButton>
        ))}
      </List>
    </Paper>
  );
});

function crearSugerenciaMenciones(usuarios: CatalogoItem[]) {
  return {
    items: ({ query }: { query: string }): ItemMencion[] =>
      usuarios
        .filter((u) => u.nombre.toLowerCase().includes(query.toLowerCase()))
        .slice(0, 8)
        .map((u) => ({ id: String(u.id), label: u.nombre })),
    render: () => {
      let componente: ReactRenderer<ListaMencionesHandle, ListaMencionesProps>;
      let desmontar: (() => void) | undefined;

      return {
        onStart: (props: SuggestionProps<ItemMencion>) => {
          componente = new ReactRenderer(ListaMenciones, { props, editor: props.editor });
          desmontar = props.mount(componente.element);
        },
        onUpdate(props: SuggestionProps<ItemMencion>) {
          componente.updateProps(props);
        },
        onKeyDown(props: SuggestionKeyDownProps) {
          if (props.event.key === "Escape") {
            desmontar?.();
            return true;
          }
          return componente.ref?.onKeyDown(props) ?? false;
        },
        onExit() {
          desmontar?.();
          componente.destroy();
        },
      };
    },
  };
}

interface Props {
  /** Solo WorkItem soporta hoy pegar imagenes en un comentario (adjunto real via tblArchivoVinculo). */
  idWorkItemParaAdjuntos?: number;
  usuarios: CatalogoItem[];
  enviando: boolean;
  placeholder?: string;
  onEnviar: (html: string) => void;
  onError: (mensaje: string) => void;
}

/** Editor enriquecido para comentarios: formato basico, @menciones e imagenes pegadas del portapapeles. */
export function EditorComentario({
  idWorkItemParaAdjuntos, usuarios, enviando, placeholder, onEnviar, onError,
}: Props) {
  const clienteQuery = useQueryClient();
  const editor = useEditor({
    extensions: [
      StarterKit,
      Placeholder.configure({ placeholder: placeholder ?? "Escribe un comentario..." }),
      ImagenProtegida,
      TextStyle,
      Color,
      Interlineado,
      TaskList,
      TaskItem.configure({ nested: true }),
      Mention.configure({
        HTMLAttributes: { class: "mencion" },
        suggestion: crearSugerenciaMenciones(usuarios),
      }),
    ],
    editorProps: {
      attributes: { class: "editor-comentario" },
      handlePaste: (view, event) => {
        const items = Array.from(event.clipboardData?.items ?? []);
        const imagen = items.find((item) => item.type.startsWith("image/"));
        const archivo = imagen?.getAsFile();
        if (!archivo) return false;

        event.preventDefault();
        if (!idWorkItemParaAdjuntos) {
          onError("No se pueden pegar imagenes aqui.");
          return true;
        }
        subirArchivo(idWorkItemParaAdjuntos, archivo)
          .then((resultado) => {
            if (!resultado) return;
            const nodo = view.state.schema.nodes.imagenProtegida.create({ guid: resultado.dato.guidArchivo });
            view.dispatch(view.state.tr.replaceSelectionWith(nodo));
            // Tambien crea un adjunto real (tblArchivoVinculo): refleja en la pestana Adjuntos.
            void clienteQuery.invalidateQueries({ queryKey: ["archivos", idWorkItemParaAdjuntos] });
          })
          .catch((error: unknown) => {
            onError(error instanceof Error ? error.message : "No se pudo subir la imagen pegada.");
          });
        return true;
      },
    },
  }, [idWorkItemParaAdjuntos]);

  const vacio = useEditorState({ editor, selector: ({ editor: instancia }) => instancia.isEmpty });
  const activo = useEditorState({
    editor,
    selector: ({ editor: instancia }) => ({
      negrita: instancia.isActive("bold"),
      cursiva: instancia.isActive("italic"),
      lista: instancia.isActive("bulletList"),
      casillas: instancia.isActive("taskList"),
    }),
  });

  const enviar = useCallback(() => {
    if (editor.isEmpty) return;
    onEnviar(editor.getHTML());
    editor.commands.clearContent();
  }, [editor, onEnviar]);

  return (
    <Paper variant="outlined" sx={{ p: 1 }}>
      <Stack direction="row" spacing={0.5} sx={{ mb: 0.5 }}>
        <IconButton size="small" color={activo.negrita ? "primary" : "default"}
          onClick={() => editor.chain().focus().toggleBold().run()}>
          <FormatBoldIcon fontSize="small" />
        </IconButton>
        <IconButton size="small" color={activo.cursiva ? "primary" : "default"}
          onClick={() => editor.chain().focus().toggleItalic().run()}>
          <FormatItalicIcon fontSize="small" />
        </IconButton>
        <IconButton size="small" color={activo.lista ? "primary" : "default"}
          onClick={() => editor.chain().focus().toggleBulletList().run()}>
          <FormatListBulletedIcon fontSize="small" />
        </IconButton>
        <Tooltip title="Lista con casillas">
          <IconButton size="small" color={activo.casillas ? "primary" : "default"}
            onClick={() => editor.chain().focus().toggleTaskList().run()}>
            <ChecklistIcon fontSize="small" />
          </IconButton>
        </Tooltip>
        <BotonColorLetra editor={editor} />
        <BotonInterlineado editor={editor} />
      </Stack>
      <Box sx={{
        border: "1px solid", borderColor: "divider", borderRadius: 1, p: 1, minHeight: 80,
        "& .editor-comentario": { outline: "none" },
        // Mismos parrafos compactos que la vista (ContenidoEnriquecido): lo que se ve al
        // capturar es lo que se ve -- y se imprime -- despues.
        ...ESTILOS_PARRAFOS,
        ...ESTILOS_CASILLAS,
        "& .editor-comentario ul, & .editor-comentario ol": { margin: "0.2em 0", paddingLeft: "1.4em" },
        "& .editor-comentario li p": { margin: 0 },
        "& .editor-comentario p.is-editor-empty:first-of-type::before": {
          content: "attr(data-placeholder)", color: "text.disabled", float: "left", height: 0, pointerEvents: "none",
        },
        "& .mencion": { color: "primary.main", fontWeight: 600 },
      }}>
        <EditorContent editor={editor} />
      </Box>
      <Stack direction="row" sx={{ justifyContent: "flex-end", mt: 1 }}>
        <Button size="small" variant="contained" disabled={enviando || vacio} onClick={enviar}>
          Comentar
        </Button>
      </Stack>
    </Paper>
  );
}
