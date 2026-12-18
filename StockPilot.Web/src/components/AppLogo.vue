<script setup lang="ts">
withDefaults(defineProps<{ size?: number }>(), { size: 32 })
</script>

<template>
  <!-- Compass mark: the "pilot" that finds the way through the stock. Same drawing as public/favicon.svg. -->
  <svg :width="size" :height="size" viewBox="0 0 120 120" aria-hidden="true" focusable="false">
    <rect width="120" height="120" fill="#129dd5" />
    <circle cx="60" cy="60" r="36" fill="none" stroke="#fff" stroke-width="8" />
    <path d="M60 28 72 60 60 92 48 60Z" fill="#fff" />
    <path d="M60 60h12L60 92 48 60Z" fill="#0c688d" />
  </svg>
</template>
