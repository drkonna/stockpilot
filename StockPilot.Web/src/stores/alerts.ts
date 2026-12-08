import { defineStore } from 'pinia'
import { ref } from 'vue'
import api from '@/services/api'

export interface LowStockAlert {
  id: number
  productId: number
  productName: string
  sku: string
  storeId: number
  storeName: string
  storeCode: string
  quantityAtDetection: number
  reorderLevelAtDetection: number
  createdAt: string
}

export const useAlertsStore = defineStore('alerts', () => {
  const items = ref<LowStockAlert[]>([])
  const loading = ref(false)

  async function fetchAlerts() {
    loading.value = true
    try {
      const { data } = await api.get<LowStockAlert[]>('/alerts/low-stock')
      items.value = data // only replaced on success: a failed poll keeps the previous alerts
    } finally {
      loading.value = false
    }
  }

  function clear() {
    items.value = []
  }

  return { items, loading, fetchAlerts, clear }
})
