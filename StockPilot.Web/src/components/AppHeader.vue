<script setup lang="ts">
import { RouterLink, useRouter } from 'vue-router'
import Button from 'primevue/button'
import { useAuthStore } from '@/stores/auth'
import AlertBell from '@/components/AlertBell.vue'

const authStore = useAuthStore()
const router = useRouter()

async function handleLogout() {
  await authStore.logout()
  router.push({ name: 'login' })
}
</script>

<template>
  <header class="app-header">
    <nav class="nav">
      <RouterLink :to="{ name: 'products' }">Προϊόντα</RouterLink>
      <RouterLink :to="{ name: 'stores' }">Καταστήματα</RouterLink>
      <RouterLink :to="{ name: 'low-stock' }">Χαμηλό απόθεμα</RouterLink>
    </nav>
    <div class="actions">
      <AlertBell />
      <Button label="Αποσύνδεση" severity="secondary" @click="handleLogout" />
    </div>
  </header>
</template>

<style scoped>
.app-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 0.75rem 2rem;
  border-bottom: 1px solid var(--p-content-border-color);
}
.nav {
  display: flex;
  gap: 1.5rem;
}
.nav a {
  color: var(--p-text-muted-color);
  text-decoration: none;
  font-weight: 500;
}
.nav a.router-link-active {
  color: var(--p-primary-color);
}
.actions {
  display: flex;
  align-items: center;
  gap: 0.75rem;
}
</style>
