<template>
  <div class="app-shell">
    <div class="app-background-decor" aria-hidden="true"></div>
    <div class="app-background-character pointer-events-none fixed bottom-4 right-4 z-0 hidden w-44 opacity-80 xl:block" aria-hidden="true">
      <img src="/assets/theme/chibi-dashboard.png" alt="" class="theme-float h-auto w-full object-contain" />
    </div>

    <AppSidebar />

    <div class="app-main" :class="{ 'sidebar-collapsed': sidebarCollapsed }">
      <AppHeader />
      <main class="app-content">
        <div class="app-content-inner">
          <slot />
        </div>
      </main>
    </div>
  </div>
</template>

<script setup lang="ts">
import '@/styles/onboarding.css'
import { computed, onMounted } from 'vue'
import { useAppStore } from '@/stores'
import { useAuthStore } from '@/stores/auth'
import { useOnboardingTour } from '@/composables/useOnboardingTour'
import { useOnboardingStore } from '@/stores/onboarding'
import AppSidebar from './AppSidebar.vue'
import AppHeader from './AppHeader.vue'

const appStore = useAppStore()
const authStore = useAuthStore()
const sidebarCollapsed = computed(() => appStore.sidebarCollapsed)
const isAdmin = computed(() => authStore.user?.role === 'admin')

const { replayTour } = useOnboardingTour({
  storageKey: isAdmin.value ? 'admin_guide' : 'user_guide',
  autoStart: true
})

const onboardingStore = useOnboardingStore()

onMounted(() => {
  onboardingStore.setReplayCallback(replayTour)
})

defineExpose({ replayTour })
</script>
