<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { useProductsStore, type Product } from '@/stores/products'
import { useLookupsStore } from '@/stores/lookups'
import { useConfirm } from 'primevue/useconfirm'
import DataTable, { type DataTablePageEvent, type DataTableSortEvent } from 'primevue/datatable'
import Column from 'primevue/column'
import InputText from 'primevue/inputtext'
import InputNumber from 'primevue/inputnumber'
import Button from 'primevue/button'
import ProductFormDialog from '@/components/ProductFormDialog.vue'
import ProductStockDialog from '@/components/ProductStockDialog.vue'
import ProductImportDialog from '@/components/ProductImportDialog.vue'
import PageHeader from '@/components/PageHeader.vue'

const authStore = useAuthStore()
const productsStore = useProductsStore()
const lookupsStore = useLookupsStore()
const confirm = useConfirm()
const stockDialogVisible = ref(false)
const stockProduct = ref<Product | null>(null)
const importVisible = ref(false)

const filters = reactive({
  search: '',
  minQuantity: null as number | null,
  maxQuantity: null as number | null,
  minPrice: null as number | null,
  maxPrice: null as number | null,
})

const pageSize = 10
const first = ref(0) // index of the first row of the current page (PrimeVue's "first")
const sortField = ref<string | undefined>(undefined)
const sortOrder = ref<number | undefined>(undefined) // 1 = ascending, -1 = descending

const dialogVisible = ref(false)
const editingProduct = ref<Product | null>(null)

// en-GB with euros: €12.50
const priceFormat = new Intl.NumberFormat('en-GB', { style: 'currency', currency: 'EUR' })
const formatPrice = (value: number) => priceFormat.format(value)

const countLabel = computed(() => {
  const n = productsStore.totalCount
  return n === 1 ? '1 product' : `${n} products`
})

async function loadProducts() {
  await productsStore.fetchProducts({
    search: filters.search || undefined,
    minQuantity: filters.minQuantity ?? undefined,
    maxQuantity: filters.maxQuantity ?? undefined,
    minPrice: filters.minPrice ?? undefined,
    maxPrice: filters.maxPrice ?? undefined,
    page: first.value / pageSize + 1,
    pageSize,
    sortBy: sortField.value ?? undefined,
    sortDir: sortOrder.value === -1 ? 'desc' : 'asc',
  })
}

// New filters always start from the first page
function applyFilters() {
  first.value = 0
  loadProducts()
}

// After a delete/save/import stay on the current page, unless it no longer exists
// (e.g. the only product of the last page was deleted).
async function reloadCurrentPage() {
  await loadProducts()
  if (first.value > 0 && first.value >= productsStore.totalCount) {
    first.value = Math.max(0, Math.floor((productsStore.totalCount - 1) / pageSize) * pageSize)
    await loadProducts()
  }
}

function onPage(event: DataTablePageEvent) {
  first.value = event.first
  loadProducts()
}

function onSort(event: DataTableSortEvent) {
  sortField.value = typeof event.sortField === 'string' ? event.sortField : undefined
  sortOrder.value = event.sortOrder ?? undefined
  first.value = 0
  loadProducts()
}

// New categories / suppliers / families may have been created by the import,
// so the dropdowns of the product form must be reloaded as well.
function handleImported() {
  reloadCurrentPage()
  lookupsStore.fetchAll()
}

function clearFilters() {
  filters.search = ''
  filters.minQuantity = null
  filters.maxQuantity = null
  filters.minPrice = null
  filters.maxPrice = null
  applyFilters()
}

function openCreateDialog() {
  editingProduct.value = null
  dialogVisible.value = true
}

function openEditDialog(product: Product) {
  editingProduct.value = product
  dialogVisible.value = true
}

function confirmDelete(product: Product) {
  confirm.require({
    message: `Are you sure you want to delete "${product.name}"?`,
    header: 'Confirm deletion',
    icon: 'pi pi-exclamation-triangle',
    acceptLabel: 'Delete',
    rejectLabel: 'Cancel',
    acceptProps: { severity: 'danger' },
    accept: async () => {
      await productsStore.deleteProduct(product.id)
      reloadCurrentPage()
    },
  })
}
function openStockDialog(product: Product) {
  stockProduct.value = product
  stockDialogVisible.value = true
}

function handleSaved() {
  reloadCurrentPage()
}

onMounted(() => {
  productsStore.fetchProducts()
  lookupsStore.fetchAll()
})
</script>

<template>
  <div class="page">
    <PageHeader title="Products" :subtitle="countLabel" />

    <!-- Subheader: filters on the left, the page's actions on the right -->
    <div class="toolbar">
      <div class="filters">
        <InputText
          v-model="filters.search"
          placeholder="Search (name/SKU)"
          @keyup.enter="applyFilters"
        />
        <InputNumber v-model="filters.minQuantity" placeholder="Min. stock" />
        <InputNumber v-model="filters.maxQuantity" placeholder="Max. stock" />
        <InputNumber
          v-model="filters.minPrice"
          placeholder="Min. price"
          mode="currency"
          currency="EUR"
          locale="el-GR"
        />
        <InputNumber
          v-model="filters.maxPrice"
          placeholder="Max. price"
          mode="currency"
          currency="EUR"
          locale="el-GR"
        />
        <Button label="Filter" icon="pi pi-filter" @click="applyFilters" />
        <Button label="Clear" severity="secondary" text @click="clearFilters" />
      </div>
      <div v-if="authStore.isAdmin" class="actions">
        <Button
          label="Import"
          icon="pi pi-file-import"
          severity="secondary"
          outlined
          @click="importVisible = true"
        />
        <Button label="New product" icon="pi pi-plus" @click="openCreateDialog" />
      </div>
    </div>

    <div class="card table-card">
      <DataTable
        :value="productsStore.products"
        :loading="productsStore.loading"
        lazy
        paginator
        :rows="10"
        :first="first"
        :totalRecords="productsStore.totalCount"
        :sortField="sortField"
        :sortOrder="sortOrder"
        stripedRows
        @page="onPage"
        @sort="onSort"
      >
        <Column field="name" header="Name" sortable />
        <Column field="sku" header="SKU" sortable />
        <Column field="quantityInStock" header="Stock" sortable />
        <Column field="unitPrice" header="Price" sortable>
          <template #body="{ data }">{{ formatPrice(data.unitPrice) }}</template>
        </Column>
        <Column field="categoryName" header="Category" />
        <Column field="supplierName" header="Supplier" />
        <Column field="productFamilyName" header="Product family" />
        <Column field="color" header="Color" />
        <Column field="size" header="Size" />
        <Column header="Actions" :bodyStyle="{ whiteSpace: 'nowrap' }">
          <template #body="{ data }">
            <Button
              icon="pi pi-building"
              text
              aria-label="Stock per store"
              @click="openStockDialog(data)"
            />
            <template v-if="authStore.isAdmin">
              <Button icon="pi pi-pencil" text aria-label="Edit" @click="openEditDialog(data)" />
              <Button
                icon="pi pi-trash"
                text
                severity="danger"
                aria-label="Delete"
                @click="confirmDelete(data)"
              />
            </template>
          </template>
        </Column>
      </DataTable>
    </div>

    <ProductFormDialog
      v-model:visible="dialogVisible"
      :product="editingProduct"
      @saved="handleSaved"
    />

    <ProductStockDialog
      v-model:visible="stockDialogVisible"
      :product="stockProduct"
      @saved="handleSaved"
    />

    <ProductImportDialog v-model:visible="importVisible" @imported="handleImported" />
  </div>
</template>

<style scoped>
.toolbar {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-start;
  justify-content: space-between;
  gap: var(--space-3);
}
.filters,
.actions {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--space-2);
}
.actions {
  margin-left: auto; /* stays on the right, also when it wraps under the filters */
}
.filters :deep(.p-inputnumber-input),
.filters :deep(.p-inputtext) {
  width: 10rem;
}
.filters > .p-inputtext:first-child {
  width: 15rem;
}
</style>
