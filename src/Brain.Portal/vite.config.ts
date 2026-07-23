import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
export default defineConfig({
  plugins: [vue()],
  server: {
    proxy: {
      '/brain-api': {
        target: 'http://127.0.0.1:5070',
        changeOrigin: true,
        rewrite: path => path.replace(/^\/brain-api/, ''),
      },
    },
  },
  test: { environment: 'happy-dom' },
})
