<template>
  <div class="auth-shell relative flex min-h-screen items-center justify-center overflow-hidden px-4 py-8 sm:px-6">
    <div class="auth-shell-decoration" aria-hidden="true"></div>
    <div class="auth-character pointer-events-none absolute bottom-0 right-0 hidden lg:block" aria-hidden="true">
      <img src="/assets/theme/chibi-dashboard.png" alt="" />
    </div>

    <div class="auth-content relative z-10 w-full max-w-md">
      <div class="auth-brand mb-6 flex items-center gap-3">
        <div class="auth-brand-mark">
          <img :src="siteLogo || '/assets/theme/brand-mascot.png'" alt="星轨漫游 Logo" class="h-full w-full object-contain" />
        </div>
        <div class="min-w-0">
          <div class="theme-eyebrow">STAR ROUTE</div>
          <h1 class="mt-1 truncate text-2xl font-extrabold">{{ siteName }}</h1>
          <p class="mt-1 truncate text-sm text-[var(--ui-text-secondary)]">{{ siteSubtitle }}</p>
        </div>
      </div>

      <div class="auth-card theme-panel p-5 sm:p-7">
        <slot />
      </div>

      <div class="mt-5 text-center text-sm text-[var(--ui-text-secondary)]">
        <slot name="footer" />
      </div>

      <div class="mt-6 text-center text-xs text-[var(--ui-text-muted)]">
        &copy; {{ currentYear }} {{ siteName }}
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted } from 'vue'
import { useAppStore } from '@/stores'
import { sanitizeUrl } from '@/utils/url'
import { resolveThemeBrandLogo } from '@/utils/branding'

const appStore = useAppStore()

const siteName = computed(() => appStore.siteName || 'Sub2API')
const siteLogo = computed(() => resolveThemeBrandLogo(
  sanitizeUrl(appStore.siteLogo || '', { allowRelative: true, allowDataUrl: true }),
  siteName.value,
))
const siteSubtitle = computed(() => appStore.cachedPublicSettings?.site_subtitle || 'Subscription to API Conversion Platform')
const currentYear = computed(() => new Date().getFullYear())

onMounted(() => {
  appStore.fetchPublicSettings()
})
</script>
