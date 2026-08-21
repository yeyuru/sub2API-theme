<template>
  <AppLayout>
    <main class="upstream-quota-page mx-auto w-full max-w-[1480px] space-y-5 px-4 py-5 sm:px-6 lg:px-8">
      <section class="quota-hero relative overflow-hidden rounded-[28px] border px-5 py-5 sm:px-7">
        <div class="relative z-10 flex flex-col gap-5 md:flex-row md:items-center md:justify-between">
          <div class="flex items-center gap-4">
            <div class="quota-hero-icon flex h-16 w-16 flex-none items-center justify-center rounded-[22px]">
              <img :src="quotaIcon" alt="" class="h-12 w-12 object-contain" aria-hidden="true" />
            </div>
            <div>
              <p class="quota-eyebrow text-xs font-bold uppercase tracking-[0.22em]">Star allowance</p>
              <h1 class="mt-1 text-2xl font-extrabold tracking-tight sm:text-3xl">
                {{ t('upstreamQuotas.title') }}
              </h1>
              <p class="mt-1 max-w-2xl text-sm quota-muted">{{ t('upstreamQuotas.description') }}</p>
            </div>
          </div>
          <button type="button" class="btn btn-secondary self-start md:self-auto" :disabled="loading" @click="load">
            <Icon name="refresh" size="md" :class="loading ? 'animate-spin' : ''" />
            {{ t('common.refresh') }}
          </button>
        </div>
      </section>

      <section v-if="loading" class="grid gap-4 md:grid-cols-2 xl:grid-cols-3" aria-live="polite">
        <div v-for="index in 6" :key="index" class="quota-card h-72 animate-pulse rounded-[24px] border p-5">
          <div class="h-5 w-2/5 rounded-full bg-current opacity-10"></div>
          <div class="mt-6 h-12 rounded-2xl bg-current opacity-[0.06]"></div>
          <div class="mt-3 h-12 rounded-2xl bg-current opacity-[0.06]"></div>
          <div class="mt-3 h-12 rounded-2xl bg-current opacity-[0.06]"></div>
        </div>
      </section>

      <section v-else-if="loadError" class="quota-state rounded-[26px] border p-8 text-center">
        <img src="/assets/theme/mascot-error.png" alt="" class="mx-auto h-36 w-36 object-contain" aria-hidden="true" />
        <h2 class="mt-2 text-lg font-bold">{{ t('upstreamQuotas.loadFailed') }}</h2>
        <p class="mt-1 text-sm quota-muted">{{ loadError }}</p>
        <button type="button" class="btn btn-primary mt-5" @click="load">{{ t('upstreamQuotas.retry') }}</button>
      </section>

      <section v-else-if="!snapshot.enabled" class="quota-state rounded-[26px] border p-8 text-center">
        <img src="/assets/theme/mascot-settings.png" alt="" class="mx-auto h-40 w-40 object-contain" aria-hidden="true" />
        <h2 class="mt-2 text-xl font-bold">{{ t('upstreamQuotas.notAuthorized') }}</h2>
        <p class="mx-auto mt-2 max-w-xl text-sm quota-muted">{{ t('upstreamQuotas.notAuthorizedHint') }}</p>
      </section>

      <section v-else-if="snapshot.accounts.length === 0" class="quota-state rounded-[26px] border p-8 text-center">
        <img src="/assets/theme/mascot-empty.png" alt="" class="mx-auto h-40 w-40 object-contain" aria-hidden="true" />
        <h2 class="mt-2 text-xl font-bold">{{ t('upstreamQuotas.noAccounts') }}</h2>
        <p class="mt-2 text-sm quota-muted">{{ t('upstreamQuotas.noAccountsHint') }}</p>
      </section>

      <section v-else class="grid items-start gap-4 md:grid-cols-2 xl:grid-cols-3">
        <article v-for="account in snapshot.accounts" :key="account.id" class="quota-card rounded-[24px] border p-5">
          <header class="flex items-start justify-between gap-3">
            <div class="min-w-0">
              <div class="flex items-center gap-2">
                <span class="quota-platform-badge rounded-full px-2.5 py-1 text-[11px] font-bold uppercase tracking-wider">
                  {{ account.platform }}
                </span>
                <span :class="statusClass(account)" class="rounded-full px-2.5 py-1 text-[11px] font-semibold">
                  {{ statusLabel(account) }}
                </span>
              </div>
              <h2 class="mt-3 truncate text-lg font-extrabold" :title="account.name">{{ account.name }}</h2>
              <p v-if="account.subscription_tier" class="mt-1 text-xs quota-muted">
                {{ t('upstreamQuotas.subscription') }} · {{ account.subscription_tier }}
              </p>
            </div>
            <div class="quota-account-orbit flex h-11 w-11 flex-none items-center justify-center rounded-2xl">
              <Icon name="chartBar" size="lg" />
            </div>
          </header>

          <div v-if="!account.available" class="quota-unavailable mt-5 rounded-2xl px-4 py-4 text-sm">
            {{ account.message || t('upstreamQuotas.unavailable') }}
          </div>

          <div v-else class="mt-5 space-y-3">
            <div v-for="window in account.windows" :key="window.key" class="quota-window rounded-2xl px-4 py-3">
              <div class="flex items-center justify-between gap-3 text-sm">
                <span class="truncate font-semibold" :title="window.label">{{ window.label }}</span>
                <span class="flex-none font-bold tabular-nums">{{ usageLabel(window) }}</span>
              </div>
              <div v-if="window.utilization !== undefined" class="quota-track mt-2 h-2.5 overflow-hidden rounded-full">
                <div class="quota-fill h-full rounded-full transition-all" :style="{ width: `${clampPercent(window.utilization)}%` }"></div>
              </div>
              <div class="mt-2 flex items-center justify-between gap-2 text-[11px] quota-muted">
                <span>{{ remainingLabel(window) }}</span>
                <span v-if="window.resets_at">{{ t('upstreamQuotas.resetAt') }} {{ formatTime(window.resets_at) }}</span>
              </div>
            </div>

            <div v-if="account.credits.length" class="quota-credits grid gap-2 sm:grid-cols-2">
              <div v-for="credit in account.credits" :key="credit.name" class="quota-credit rounded-2xl px-3 py-3">
                <p class="truncate text-[11px] quota-muted">{{ credit.name }}</p>
                <p class="mt-1 text-base font-extrabold tabular-nums">{{ formatNumber(credit.amount) }}</p>
              </div>
            </div>

            <div v-if="account.windows.length === 0 && account.credits.length === 0" class="quota-unavailable rounded-2xl px-4 py-4 text-sm">
              {{ t('upstreamQuotas.noQuotaData') }}
            </div>
          </div>

          <footer class="mt-5 flex items-center justify-between border-t pt-3 text-[11px] quota-muted">
            <span>{{ account.source || t('upstreamQuotas.unknownSource') }}</span>
            <span v-if="account.updated_at">{{ formatTime(account.updated_at) }}</span>
          </footer>
        </article>
      </section>

      <p v-if="snapshot.enabled && snapshot.accounts.length" class="pb-2 text-center text-xs quota-muted">
        {{ t('upstreamQuotas.safeNotice') }}
      </p>
    </main>
  </AppLayout>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import AppLayout from '@/components/layout/AppLayout.vue'
import Icon from '@/components/icons/Icon.vue'
import userAPI, {
  type MyUpstreamQuotasResponse,
  type UpstreamQuotaAccount,
  type UpstreamQuotaWindow,
} from '@/api/user'
import { extractApiErrorMessage } from '@/utils/apiError'
import { themeModuleIcon } from '@/utils/themeIcons'

const { t, locale } = useI18n()
const quotaIcon = themeModuleIcon('upstreams')
const loading = ref(false)
const loadError = ref('')
const snapshot = ref<MyUpstreamQuotasResponse>({ enabled: false, accounts: [] })

function clampPercent(value: number): number {
  return Math.max(0, Math.min(100, Number.isFinite(value) ? value : 0))
}

function formatNumber(value: number): string {
  return new Intl.NumberFormat(locale.value, { maximumFractionDigits: 2 }).format(value)
}

function formatTime(value: string): string {
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return '-'
  return new Intl.DateTimeFormat(locale.value, {
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  }).format(date)
}

function usageLabel(window: UpstreamQuotaWindow): string {
  if (window.utilization !== undefined) return `${clampPercent(window.utilization).toFixed(1)}%`
  if (window.remaining !== undefined && window.limit !== undefined) {
    return `${formatNumber(window.remaining)} / ${formatNumber(window.limit)}`
  }
  if (window.used_requests !== undefined && window.limit_requests !== undefined) {
    return `${formatNumber(window.used_requests)} / ${formatNumber(window.limit_requests)}`
  }
  return t('upstreamQuotas.unknown')
}

function remainingLabel(window: UpstreamQuotaWindow): string {
  if (window.remaining !== undefined) {
    return t('upstreamQuotas.remaining', { value: formatNumber(window.remaining) })
  }
  if (window.used_requests !== undefined) {
    return t('upstreamQuotas.used', { value: formatNumber(window.used_requests) })
  }
  return t('upstreamQuotas.usage')
}

function statusLabel(account: UpstreamQuotaAccount): string {
  if (!account.available) return t('upstreamQuotas.statusUnavailable')
  if (!account.schedulable) return t('upstreamQuotas.statusPaused')
  return t('upstreamQuotas.statusNormal')
}

function statusClass(account: UpstreamQuotaAccount): string {
  if (!account.available) return 'quota-status quota-status-error'
  if (!account.schedulable) return 'quota-status quota-status-warning'
  return 'quota-status quota-status-success'
}

async function load() {
  loading.value = true
  loadError.value = ''
  try {
    snapshot.value = await userAPI.getMyUpstreamQuotas()
  } catch (error: unknown) {
    loadError.value = extractApiErrorMessage(error, t('upstreamQuotas.loadFailed'))
  } finally {
    loading.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.upstream-quota-page { color: var(--ui-text); }
.quota-hero,
.quota-card,
.quota-state {
  border-color: color-mix(in srgb, var(--ui-primary) 24%, var(--ui-border));
  background: color-mix(in srgb, var(--ui-surface-raised) 88%, transparent);
  box-shadow: var(--ui-shadow);
  backdrop-filter: blur(18px);
}
.quota-hero::after {
  content: '';
  position: absolute;
  inset: auto -5% -80% 38%;
  height: 210px;
  border-radius: 999px;
  background: linear-gradient(105deg, color-mix(in srgb, var(--ui-primary) 22%, transparent), color-mix(in srgb, var(--ui-accent) 18%, transparent));
  transform: rotate(-7deg);
}
.quota-hero-icon,
.quota-account-orbit {
  background: color-mix(in srgb, var(--ui-primary) 14%, var(--ui-surface));
  color: var(--ui-primary);
  box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--ui-primary) 22%, transparent);
}
.quota-eyebrow { color: var(--ui-accent); }
.quota-muted { color: var(--ui-text-muted); }
.quota-platform-badge { color: var(--ui-primary); background: color-mix(in srgb, var(--ui-primary) 14%, transparent); }
.quota-window,
.quota-credit,
.quota-unavailable { background: color-mix(in srgb, var(--ui-primary) 7%, var(--ui-surface)); }
.quota-unavailable { color: var(--ui-text-muted); }
.quota-track { background: color-mix(in srgb, var(--ui-primary) 12%, var(--ui-border)); }
.quota-fill { background: linear-gradient(90deg, var(--ui-primary), var(--ui-accent)); }
.quota-status-success { color: var(--ui-success); background: color-mix(in srgb, var(--ui-success) 14%, transparent); }
.quota-status-warning { color: var(--ui-warning); background: color-mix(in srgb, var(--ui-warning) 14%, transparent); }
.quota-status-error { color: var(--ui-danger); background: color-mix(in srgb, var(--ui-danger) 14%, transparent); }
.quota-card footer { border-color: color-mix(in srgb, var(--ui-border) 78%, transparent); }
</style>
