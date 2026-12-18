<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useConfirm } from 'primevue/useconfirm'
import { useToast } from 'primevue/usetoast'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import { useAuthStore } from '@/stores/auth'
import { useStoresStore, type Store } from '@/stores/stores'
import { getApiErrorMessage } from '@/utils/apiError'
import StoreFormDialog from '@/components/StoreFormDialog.vue'
import PageHeader from '@/components/PageHeader.vue'

const authStore = useAuthStore()
const storesStore = useStoresStore()
const confirm = useConfirm()
const toast = useToast()

const dialogVisible = ref(false)
const editingStore = ref<Store | null>(null)

const countLabel = computed(() => {
  const n = storesStore.stores.length
  return n === 1 ? '1 store' : `${n} stores`
})

function openCreateDialog() {
  editingStore.value = null
  dialogVisible.value = true
}

function openEditDialog(store: Store) {
  editingStore.value = store
  dialogVisible.value = true
}

function confirmDelete(store: Store) {
  confirm.require({
    message: `Are you sure you want to delete the store "${store.name}"?`,
    header: 'Confirm deletion',
    icon: 'pi pi-exclamation-triangle',
    acceptLabel: 'Delete',
    rejectLabel: 'Cancel',
    acceptProps: { severity: 'danger' },
    accept: async () => {
      try {
        await storesStore.deleteStore(store.id)
        toast.add({ severity: 'success', summary: 'Store deleted', life: 3000 })
        await storesStore.fetchStores()
      } catch (error) {
        toast.add({
          severity: 'error',
          summary: 'Could not delete',
          detail: getApiErrorMessage(error),
          life: 5000,
        })
      }
    },
  })
}

function handleSaved() {
  storesStore.fetchStores()
}

onMounted(() => {
  storesStore.fetchStores()
})
</script>

<template>
  <div class="page">
    <PageHeader title="Stores" :subtitle="countLabel" />

    <div v-if="authStore.isAdmin" class="toolbar">
      <Button label="New store" icon="pi pi-plus" @click="openCreateDialog" />
    </div>

    <div class="card table-card">
      <DataTable :value="storesStore.stores" :loading="storesStore.loading" stripedRows>
        <Column field="name" header="Name" />
        <Column field="code" header="Code" />
        <Column header="Type">
          <template #body="{ data }">
            <Tag v-if="data.isCentral" value="Central" severity="success" />
          </template>
        </Column>
        <Column v-if="authStore.isAdmin" header="Actions">
          <template #body="{ data }">
            <Button icon="pi pi-pencil" text @click="openEditDialog(data)" />
            <Button
              icon="pi pi-trash"
              text
              severity="danger"
              :disabled="data.isCentral"
              @click="confirmDelete(data)"
            />
          </template>
        </Column>
      </DataTable>
    </div>

    <StoreFormDialog v-model:visible="dialogVisible" :store="editingStore" @saved="handleSaved" />
  </div>
</template>

<style scoped>
.toolbar {
  display: flex;
  justify-content: flex-end;
}
</style>
