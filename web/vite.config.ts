import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Dev: the React app runs on :5173 and proxies /api and /mcp to the ASP.NET Core API on :5080.
// Build: output goes to the API's wwwroot so one process serves everything on :5080.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': 'http://localhost:5080',
    },
  },
  build: {
    outDir: '../src/Forge.Api/wwwroot',
    emptyOutDir: true,
  },
})
