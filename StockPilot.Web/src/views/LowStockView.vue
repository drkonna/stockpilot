<script setup lang="ts">
import { computed, onMounted } from 'vue'
import { useToast } from 'primevue/usetoast'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import { useLowStockStore } from '@/stores/lowStock'
import { getApiErrorMessage } from '@/utils/apiError'
import PageHeader from '@/components/PageHeader.vue'

const lowStockStore = useLowStockStore()
const toast = useToast()

const countLabel = computed(() => {
  const n = lowStockStore.items.length
  return n === 1 ? '1 item below its reorder level' : `${n} items below their reorder level`
})

onMounted(async () => {
  try {
    await lowStockStore.fetchLowStock()
  } catch (error) {
    toast.add({
      severity: 'error',
      summary: 'Could not load',
      detail: getApiErrorMessage(error),
      life: 5000,
    })
  }
})
</script>

<template>
  <div class="page">
    <PageHeader title="Low stock" :subtitle="countLabel" />

    <div class="card table-card">
      <DataTable :value="lowStockStore.items" :loading="lowStockStore.loading" stripedRows>
        <Column header="Product">
          <template #body="{ data }">
            {{ data.productName }} <small class="sku">({{ data.sku }})</small>
          </template>
        </Column>
        <Column field="storeName" header="Store" />
        <Column field="quantity" header="Quantity" />
        <Column field="reorderLevel" header="Reorder level" />
        <Column header="Status">
          <template #body="{ data }">
            <Tag v-if="data.quantity === 0" value="Out of stock" severity="danger" />
            <Tag v-else value="Low" severity="warn" />
          </template>
        </Column>
        <template #empty>No products are below their reorder level.</template>
      </DataTable>
    </div>
  </div>
</template>

<style scoped>
.sku {
  color: var(--p-text-muted-color);
}
</style>
