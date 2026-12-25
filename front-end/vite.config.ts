import { readFileSync } from 'node:fs'
import { defineConfig, loadEnv } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '')
  const path = env.SMART_SOCIETY_DEV_PFX
  const password = env.SMART_SOCIETY_DEV_PFX_PASSWORD
  const apiTarget = env.SMART_SOCIETY_API_TARGET || 'https://localhost:44377'
  const proxyOrigin = env.SMART_SOCIETY_PROXY_ORIGIN || 'https://localhost:5173'
  const apiUrl = new URL(apiTarget)
  const proxyUrl = new URL(proxyOrigin)
  if (!['http:', 'https:'].includes(apiUrl.protocol) || apiUrl.username || apiUrl.password ||
      apiUrl.pathname !== '/' || apiUrl.search || apiUrl.hash) {
    throw new Error('SMART_SOCIETY_API_TARGET must be an HTTP or HTTPS origin.')
  }
  if (proxyUrl.protocol !== 'https:' || proxyUrl.username || proxyUrl.password ||
      proxyUrl.pathname !== '/' || proxyUrl.search || proxyUrl.hash) {
    throw new Error('SMART_SOCIETY_PROXY_ORIGIN must be an approved HTTPS origin.')
  }
  if ((path && !password) || (!path && password)) {
    throw new Error('Both SMART_SOCIETY_DEV_PFX and SMART_SOCIETY_DEV_PFX_PASSWORD are required for HTTPS.')
  }
  return {
    base: '/',
    plugins: [react()],
    server: {
      ...(path && password ? { https: { pfx: readFileSync(path), passphrase: password } } : {}),
      proxy: {
        '/api': {
          target: apiUrl.origin,
          changeOrigin: true,
          secure: false,
          headers: { Origin: proxyUrl.origin },
        },
      },
    },
  }
})
