<script setup lang="ts">
import Toast from 'primevue/toast'
import ConfirmDialog from 'primevue/confirmdialog'
import ProgressSpinner from 'primevue/progressspinner'
import AppTopBar from '@/components/AppTopBar.vue'
import { useAuthStore } from '@/stores/auth'

const authStore = useAuthStore()
</script>

<template>
  <Toast />
  <ConfirmDialog />
  <div v-if="!authStore.isReady" class="boot">
    <ProgressSpinner />
  </div>
  <template v-else>
    <AppTopBar v-if="authStore.token" />
    <RouterView />
  </template>
</template>

<style scoped>
.boot {
  display: flex;
  justify-content: center;
  padding: 4rem;
}
</style>
