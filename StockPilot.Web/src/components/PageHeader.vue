<script setup lang="ts">
defineProps<{
  title: string
  subtitle?: string
}>()
</script>

<template>
  <div class="page-header">
    <h1>{{ title }}</h1>
    <p v-if="subtitle" class="subtitle">{{ subtitle }}</p>
  </div>
</template>

<style scoped>
.page-header {
  padding-left: var(--space-3);
  border-left: 4px solid var(--brand);
}
h1 {
  font-size: 1.625rem;
  letter-spacing: -0.015em;
}
.subtitle {
  margin: var(--space-1) 0 0;
  color: var(--p-text-muted-color);
  font-size: 0.875rem;
}
</style>
