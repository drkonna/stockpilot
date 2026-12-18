import { createApp } from 'vue'
import { createPinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ConfirmationService from 'primevue/confirmationservice'
import ToastService from 'primevue/toastservice'
import 'primeicons/primeicons.css'
import './assets/main.css'
import { StockPilotPreset } from './theme/preset'

import App from './App.vue'
import router from './router'

const app = createApp(App)

app.use(createPinia())
app.use(router)
app.use(PrimeVue, {
  theme: {
    preset: StockPilotPreset,
    // Light mode only for now: without this, Aura follows the OS dark setting.
    options: { darkModeSelector: false },
  },
})
app.use(ConfirmationService)
app.use(ToastService)

app.mount('#app')
