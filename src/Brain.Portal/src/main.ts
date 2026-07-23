import { createApp } from 'vue'
import App from './App.vue'
import './styles/galaxy-tokens.css'
import './styles/galaxy-utilities.css'

createApp(App).mount('#app')

if ('serviceWorker' in navigator && import.meta.env.PROD) {
  window.addEventListener('load', () => {
    void navigator.serviceWorker.register('/sw.js', { scope: '/' })
  })
}
