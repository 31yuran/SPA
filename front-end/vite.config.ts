import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig(({ mode }) => {
  const api = 
    mode == '5059' ? 'http://localhost:5059' : 'http://localhost:8080'

  return {
    plugins: [react()],
    server: {
      proxy: {
        '/api': {
          target: process.env.VITE_API_PROXY_TARGET ?? api,
          changeOrigin: true,
        },
        '/hubs': {
          target: process.env.VITE_API_PROXY_TARGET ?? api,
          changeOrigin: true,
          ws: true,
        },
        '/graphql': {
          target: process.env.VITE_API_PROXY_TARGET ?? api,
          changeOrigin: true,
        },
      },
    },
  }
})
