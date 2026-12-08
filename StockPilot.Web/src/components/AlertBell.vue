<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import Button from 'primevue/button'
import Popover from 'primevue/popover'
import { useAlertsStore } from '@/stores/alerts'

const POLL_INTERVAL_MS = 60_000
const MAX_SHOWN = 5

const alertsStore = useAlertsStore()
const popover = ref<InstanceType<typeof Popover> | null>(null)
let timer: ReturnType<typeof setInterval> | undefined

const count = computed(() => alertsStore.items.length)
const shown = computed(() => alertsStore.items.slice(0, MAX_SHOWN))

async function refresh() {
  try {
    await alertsStore.fetchAlerts()
  } catch {
    // A background poll must not interrupt the user: keep the previous alerts and try again on the next tick.
  }
}

function formatDate(iso: string) {
  return new Date(iso).toLocaleString('el-GR', { dateStyle: 'short', timeStyle: 'short' })
}

onMounted(() => {
  refresh()
  timer = setInterval(refresh, POLL_INTERVAL_MS)
})

onUnmounted(() => {
  clearInterval(timer)
  alertsStore.clear() // the next user to log in must not see these alerts, even for a moment
})
</script>

<template>
  <Button
    icon="pi pi-bell"
    text
    rounded
    severity="secondary"
    aria-label="Ειδοποιήσεις"
    :badge="count > 0 ? String(count) : undefined"
    badge-severity="danger"
    @click="popover?.toggle($event)"
  />
  <Popover ref="popover">
    <div class="alerts">
      <p v-if="count === 0" class="empty">Δεν υπάρχουν ειδοποιήσεις.</p>
      <ul v-else>
        <li v-for="alert in shown" :key="alert.id">
          <strong>{{ alert.productName }}</strong>
          <small>
            {{ alert.storeName }} · ποσότητα {{ alert.quantityAtDetection }} / όριο
            {{ alert.reorderLevelAtDetection }}
          </small>
          <small class="when">{{ formatDate(alert.createdAt) }}</small>
        </li>
      </ul>
      <p v-if="count > MAX_SHOWN" class="more">+{{ count - MAX_SHOWN }} ακόμη</p>
      <RouterLink :to="{ name: 'low-stock' }" @click="popover?.hide()">
        Όλο το χαμηλό απόθεμα
      </RouterLink>
    </div>
  </Popover>
</template>

<style scoped>
.alerts {
  min-width: 18rem;
}
ul {
  list-style: none;
  margin: 0 0 0.75rem;
  padding: 0;
}
li {
  display: flex;
  flex-direction: column;
  padding: 0.5rem 0;
  border-bottom: 1px solid var(--p-content-border-color);
}
small {
  color: var(--p-text-muted-color);
}
.empty,
.more {
  color: var(--p-text-muted-color);
}
</style>
+
