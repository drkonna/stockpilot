<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Button from 'primevue/button'
import Message from 'primevue/message'
import AppLogo from '@/components/AppLogo.vue'
import axios from 'axios'

const email = ref('')
const password = ref('')
const errorMessage = ref('')
const loading = ref(false)

const authStore = useAuthStore()
const router = useRouter()

async function handleSubmit() {
  errorMessage.value = ''
  loading.value = true
  try {
    await authStore.register({ email: email.value, password: password.value })
    await authStore.login({ email: email.value, password: password.value })
    router.push({ name: 'products' })
  } catch (error) {
    if (axios.isAxiosError(error) && error.response?.data?.message) {
      errorMessage.value = error.response.data.message
    } else {
      errorMessage.value = 'Something went wrong while signing up.'
    }
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <div class="register-page">
    <div class="card auth-card">
      <div class="brand">
        <AppLogo :size="48" />
        <span class="brand-name">StockPilot</span>
        <h1>Sign up</h1>
      </div>
      <form @submit.prevent="handleSubmit">
        <div class="field">
          <label for="email">Email</label>
          <InputText id="email" v-model="email" type="email" autocomplete="email" required fluid />
        </div>
        <div class="field">
          <label for="password">Password</label>
          <Password
            v-model="password"
            inputId="password"
            autocomplete="new-password"
            toggleMask
            required
            fluid
          />
        </div>
        <Message v-if="errorMessage" severity="error">{{ errorMessage }}</Message>
        <Button type="submit" label="Sign up" :loading="loading" fluid />
      </form>
      <p class="switch">Already have an account? <RouterLink to="/login">Log in</RouterLink></p>
    </div>
  </div>
</template>

<style scoped>
.register-page {
  min-height: 100vh;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: var(--space-4);
}
.auth-card {
  width: 100%;
  max-width: 24rem;
  padding: var(--space-6);
  display: flex;
  flex-direction: column;
  gap: var(--space-5);
}
.brand {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: var(--space-3);
  text-align: center;
}
.brand-name {
  font-size: 1.25rem;
  font-weight: 700;
  letter-spacing: -0.01em;
}
h1 {
  font-size: 1.125rem;
  font-weight: 600;
  color: var(--p-text-muted-color);
}
/* The gap must be on the form itself: the fields are its children, not the page's. */
form {
  display: flex;
  flex-direction: column;
  gap: var(--space-4);
}
.field {
  display: flex;
  flex-direction: column;
  gap: var(--space-2);
}
label {
  font-size: 0.875rem;
  font-weight: 500;
}
.switch {
  margin: 0;
  text-align: center;
  font-size: 0.875rem;
  color: var(--p-text-muted-color);
}
</style>
