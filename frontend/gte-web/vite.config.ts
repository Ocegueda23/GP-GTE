import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// https://vite.dev/config/
export default defineConfig({
  // La SPA vive bajo /GTE/ (IIS la publica en sindet.mx/GTE y la API usa UsePathBase("/GTE")).
  // Un solo build sirve igual desde IIS que desde el servicio en el puerto 5090.
  base: '/GTE/',
  plugins: [react()],
})
