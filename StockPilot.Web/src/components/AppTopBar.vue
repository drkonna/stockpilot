<script setup lang="ts">
import { ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import Button from 'primevue/button'
import Drawer from 'primevue/drawer'
import { useAuthStore } from '@/stores/auth'
import AlertBell from '@/components/AlertBell.vue'
import AppLogo from '@/components/AppLogo.vue'

const authStore = useAuthStore()
const router = useRouter()
const route = useRoute()

const menuOpen = ref(false)

const links = [
  { name: 'products', label: 'Προϊόντα', icon: 'pi pi-box' },
  { name: 'stores', label: 'Καταστήματα', icon: 'pi pi-building' },
  { name: 'low-stock', label: 'Χαμηλό απόθεμα', icon: 'pi pi-exclamation-triangle' },
]

// Picking a page closes the menu, whichever way the navigation happened.
watch(
  () => route.fullPath,
  () => {
    menuOpen.value = false
  },
)

async function handleLogout() {
  menuOpen.value = false
  await authStore.logout()
  router.push({ name: 'login' })
}
</script>

<template>
  <header class="topbar">
    <Button
      icon="pi pi-bars"
      text
      severity="secondary"
      aria-label="Μενού"
      aria-controls="app-menu"
      :aria-expanded="menuOpen"
      @click="menuOpen = true"
    />
    <RouterLink :to="{ name: 'products' }" class="brand">
      <AppLogo :size="30" />
      <span class="brand-name">StockPilot</span>
    </RouterLink>
    <div class="spacer" />
    <AlertBell />
  </header>

  <Drawer v-model:visible="menuOpen" id="app-menu" class="app-menu">
    <template #header>
      <div class="brand">
        <AppLogo :size="30" />
        <span class="brand-name">StockPilot</span>
      </div>
    </template>

    <nav class="menu" aria-label="Κύριο μενού">
      <RouterLink
        v-for="link in links"
        :key="link.name"
        :to="{ name: link.name }"
        class="menu-link"
        active-class="active"
      >
        <i :class="link.icon" aria-hidden="true" />
        <span>{{ link.label }}</span>
      </RouterLink>
    </nav>

    <template #footer>
      <div class="menu-footer">
        <span class="role">{{ authStore.isAdmin ? 'Διαχειριστής' : 'Χρήστης' }}</span>
        <Button
          label="Αποσύνδεση"
          icon="pi pi-sign-out"
          severity="secondary"
          outlined
          fluid
          @click="handleLogout"
        />
      </div>
    </template>
  </Drawer>
</template>

<style scoped>
.topbar {
  position: sticky;
  top: 0;
  z-index: 10;
  height: var(--topbar-height);
  display: flex;
  align-items: center;
  gap: var(--space-2);
  padding: 0 var(--space-4);
  background: var(--p-content-background);
  border-bottom: 1px solid var(--p-content-border-color);
}
.brand {
  display: flex;
  align-items: center;
  gap: var(--space-2);
  text-decoration: none;
}
.brand-name {
  font-size: 1.125rem;
  font-weight: 700;
  letter-spacing: -0.01em;
  color: var(--p-text-color);
}
.spacer {
  flex: 1;
}
.menu {
  display: flex;
  flex-direction: column;
  gap: var(--space-1);
}
.menu-link {
  display: flex;
  align-items: center;
  gap: var(--space-3);
  padding: var(--space-3) var(--space-3);
  border-radius: var(--p-border-radius-md);
  color: var(--p-text-color);
  text-decoration: none;
  font-weight: 500;
}
.menu-link:hover {
  background: var(--p-content-hover-background);
}
.menu-link.active {
  background: var(--p-primary-50);
  color: var(--p-primary-700);
}
.menu-link.active i {
  color: var(--brand);
}
.menu-footer {
  display: flex;
  flex-direction: column;
  gap: var(--space-3);
}
.role {
  font-size: 0.8125rem;
  color: var(--p-text-muted-color);
}
</style>
