<template>
  <aside class="mascot-assistant" :class="`mascot-mode-${mascotMode}`" aria-live="polite">
    <button
      v-if="mascotMode === 'hidden'"
      type="button"
      class="mascot-restore"
      title="显示星璃酱"
      aria-label="显示星璃酱"
      @click="setMascotMode('visible')"
    >
      <Icon name="sparkles" size="md" />
    </button>

    <template v-else>
      <button
        type="button"
        class="mascot-trigger"
        :class="{ 'is-open': open }"
        :title="open ? '收起星璃酱' : '打开星璃酱'"
        :aria-label="open ? '收起星璃酱' : '打开星璃酱'"
        @click="toggleOpen"
      >
        <span class="mascot-trigger-orbit" aria-hidden="true"></span>
        <img
          v-if="mascotMode === 'visible'"
          src="/assets/theme/chibi-dashboard.png"
          alt=""
          class="mascot-trigger-image"
        />
        <Icon v-else name="sparkles" size="lg" />
      </button>

      <transition name="mascot-panel">
        <section v-if="open" class="mascot-panel" aria-label="星璃酱数据面板" @click.stop>
          <header class="mascot-panel-header">
            <div class="mascot-panel-heading">
              <img src="/assets/theme/chibi-avatar.png" alt="" class="mascot-panel-avatar" />
              <div>
                <p class="mascot-kicker">STAR ROUTE</p>
                <h2>{{ greetingName }} · 星璃酱</h2>
              </div>
            </div>
            <div class="mascot-panel-actions">
              <button type="button" title="刷新数据" aria-label="刷新数据" :disabled="loading" @click="loadSnapshot">
                <Icon name="refresh" size="sm" :class="{ 'animate-spin': loading }" />
              </button>
              <button type="button" title="隐藏星璃酱" aria-label="隐藏星璃酱" @click="hideMascot">
                <Icon name="eyeOff" size="sm" />
              </button>
              <button type="button" title="关闭面板" aria-label="关闭面板" @click="open = false">
                <Icon name="x" size="sm" />
              </button>
            </div>
          </header>

          <div v-if="errorMessage" class="mascot-error">
            <Icon name="exclamationCircle" size="sm" />
            <span>{{ errorMessage }}</span>
          </div>

          <div v-if="loading && !userStats && !adminStats" class="mascot-loading">
            <span class="mascot-loading-orbit"></span>
            <span>星璃酱正在读取数据…</span>
          </div>

          <template v-else-if="authStore.isAdmin && adminStats">
            <div class="mascot-metric-grid mascot-metric-grid-admin">
              <div class="mascot-metric mascot-metric-blue">
                <span>今日 Token</span>
                <strong>{{ compactNumber(adminStats.stats.today_tokens) }}</strong>
              </div>
              <div class="mascot-metric mascot-metric-gold">
                <span>今日请求</span>
                <strong>{{ compactNumber(adminStats.stats.today_requests) }}</strong>
              </div>
              <div class="mascot-metric mascot-metric-purple">
                <span>当前并发</span>
                <strong>{{ compactNumber(adminStats.realtime.active_requests) }}</strong>
              </div>
              <div class="mascot-metric mascot-metric-green">
                <span>错误率</span>
                <strong>{{ percent(adminStats.realtime.error_rate) }}</strong>
              </div>
            </div>
            <div class="mascot-summary-row">
              <span><Icon name="users" size="xs" /> {{ compactNumber(adminStats.stats.total_users) }} 位用户</span>
              <span><Icon name="server" size="xs" /> {{ compactNumber(adminStats.stats.total_accounts) }} 个上游</span>
              <span><Icon name="clock" size="xs" /> {{ compactNumber(adminStats.realtime.average_response_time) }}ms</span>
            </div>
          </template>

          <template v-else-if="userStats">
            <div class="mascot-metric-grid">
              <div class="mascot-metric mascot-metric-blue">
                <span>今日 Token</span>
                <strong>{{ compactNumber(userStats.today_tokens) }}</strong>
              </div>
              <div class="mascot-metric mascot-metric-gold">
                <span>今日请求</span>
                <strong>{{ compactNumber(userStats.today_requests) }}</strong>
              </div>
              <div class="mascot-metric mascot-metric-purple">
                <span>余额</span>
                <strong>{{ money(authStore.user?.balance) }}</strong>
              </div>
              <div class="mascot-metric mascot-metric-green">
                <span>API Key</span>
                <strong>{{ userStats.active_api_keys }}/{{ userStats.total_api_keys }}</strong>
              </div>
            </div>

            <div class="mascot-usage-strip">
              <div>
                <span>累计 Token</span>
                <strong>{{ compactNumber(userStats.total_tokens) }}</strong>
              </div>
              <div>
                <span>今日消费</span>
                <strong>{{ money(userStats.today_actual_cost) }}</strong>
              </div>
              <div>
                <span>近 5 分钟</span>
                <strong>{{ compactNumber(userStats.rpm) }} RPM</strong>
              </div>
            </div>

            <div v-if="quotaRows.length" class="mascot-quotas">
              <div class="mascot-section-label">额度航线</div>
              <div v-for="quota in quotaRows" :key="quota.name" class="mascot-quota-row">
                <div class="mascot-quota-label">
                  <span>{{ quota.name }}</span>
                  <span>{{ quota.limit == null ? '未设置' : `${compactNumber(quota.used)} / ${compactNumber(quota.limit)}` }}</span>
                </div>
                <div v-if="quota.limit != null" class="mascot-progress">
                  <span :style="{ width: `${quota.ratio}%` }"></span>
                </div>
              </div>
            </div>
          </template>

          <div v-else class="mascot-empty">
            <Icon name="sparkles" size="lg" />
            <span>登录后可以查看星璃酱数据</span>
          </div>

          <div class="mascot-mode-switcher" aria-label="星璃酱显示方式">
            <span>星璃酱显示</span>
            <button type="button" :class="{ active: mascotMode === 'visible' }" @click="setMascotMode('visible')">人物</button>
            <button type="button" :class="{ active: mascotMode === 'star-only' }" @click="setMascotMode('star-only')">星标</button>
            <button type="button" @click="hideMascot">隐藏</button>
          </div>

          <footer class="mascot-quick-actions">
            <button v-for="action in quickActions" :key="action.label" type="button" @click="go(action.path)">
              <Icon :name="action.icon" size="sm" />
              <span>{{ action.label }}</span>
            </button>
          </footer>

          <div v-if="lastUpdated" class="mascot-updated">星璃酱更新于 {{ lastUpdated }}</div>
        </section>
      </transition>
    </template>
  </aside>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import Icon from '@/components/icons/Icon.vue'
import { useAuthStore } from '@/stores/auth'
import { usageAPI, type UserDashboardStats } from '@/api/usage'
import { getMyPlatformQuotas } from '@/api/user'
import { getRealtimeMetrics, getStats, type DashboardSnapshotV2Stats } from '@/api/admin/dashboard'
import { useThemePreferences } from '@/theme/preferences'

interface QuotaRow {
  name: string
  used: number
  limit: number | null
  ratio: number
}

interface AdminSnapshot {
  stats: DashboardSnapshotV2Stats
  realtime: Awaited<ReturnType<typeof getRealtimeMetrics>>
}

const router = useRouter()
const authStore = useAuthStore()
const { mascotMode, setMascotMode } = useThemePreferences()

const open = ref(false)
const loading = ref(false)
const errorMessage = ref('')
const lastUpdated = ref('')
const userStats = ref<UserDashboardStats | null>(null)
const adminStats = ref<AdminSnapshot | null>(null)
const quotas = ref<unknown[]>([])
let refreshTimer: ReturnType<typeof setInterval> | null = null
let requestId = 0

const greetingName = computed(() => {
  const user = authStore.user
  return user?.username?.trim() || user?.email?.split('@')[0] || '旅人'
})

const quotaRows = computed<QuotaRow[]>(() => quotas.value.map((raw, index) => {
  const item = (raw || {}) as Record<string, unknown>
  const name = String(item.platform_name || item.platform || item.name || `航线 ${index + 1}`)
  const used = numberValue(item.daily_used ?? item.daily_usage ?? item.used ?? item.used_usd)
  const limit = nullableNumber(item.daily_limit ?? item.daily_limit_usd ?? item.limit ?? item.limit_usd)
  const ratio = limit && limit > 0 ? Math.min(100, Math.round((used / limit) * 100)) : 0
  return { name, used, limit, ratio }
}).filter((quota) => quota.limit != null || quota.used > 0))

const quickActions = computed(() => authStore.isAdmin
  ? [
      { label: '上游账号', path: '/admin/accounts', icon: 'server' as const },
      { label: '价格路由', path: '/admin/channels/pricing', icon: 'sparkles' as const },
      { label: '用户管理', path: '/admin/users', icon: 'users' as const },
      { label: '运维监控', path: '/admin/ops', icon: 'chart' as const }
    ]
  : [
      { label: 'API Key', path: '/keys', icon: 'key' as const },
      { label: '使用记录', path: '/usage', icon: 'chart' as const },
      { label: '可用模型', path: '/model-plaza', icon: 'sparkles' as const },
      { label: '账户安全', path: '/profile', icon: 'shield' as const }
    ])

function numberValue(value: unknown): number {
  const parsed = Number(value)
  return Number.isFinite(parsed) ? parsed : 0
}

function nullableNumber(value: unknown): number | null {
  if (value == null || value === '') return null
  const parsed = Number(value)
  return Number.isFinite(parsed) ? parsed : null
}

function compactNumber(value: unknown): string {
  const parsed = numberValue(value)
  if (parsed >= 1_000_000_000) return `${(parsed / 1_000_000_000).toFixed(1)}B`
  if (parsed >= 1_000_000) return `${(parsed / 1_000_000).toFixed(1)}M`
  if (parsed >= 1_000) return `${(parsed / 1_000).toFixed(1)}K`
  return Math.round(parsed).toLocaleString('zh-CN')
}

function money(value: unknown): string {
  const parsed = numberValue(value)
  return `$${parsed.toFixed(4)}`
}

function percent(value: unknown): string {
  const parsed = numberValue(value)
  return `${(parsed <= 1 ? parsed * 100 : parsed).toFixed(1)}%`
}

function hideMascot(): void {
  open.value = false
  setMascotMode('hidden')
}

function toggleOpen(): void {
  open.value = !open.value
}

function go(path: string): void {
  open.value = false
  void router.push(path)
}

async function loadSnapshot(): Promise<void> {
  const currentRequestId = ++requestId
  if (!authStore.user) return
  loading.value = true
  errorMessage.value = ''

  try {
    if (authStore.isAdmin) {
      const [stats, realtime] = await Promise.all([getStats(), getRealtimeMetrics()])
      if (currentRequestId !== requestId) return
      adminStats.value = { stats, realtime }
    } else {
      const [stats, quotaResponse] = await Promise.all([usageAPI.getDashboardStats(), getMyPlatformQuotas()])
      if (currentRequestId !== requestId) return
      userStats.value = stats
      quotas.value = (quotaResponse.platform_quotas || []) as unknown[]
    }
    lastUpdated.value = new Date().toLocaleTimeString('zh-CN', { hour: '2-digit', minute: '2-digit' })
  } catch (error) {
    if (currentRequestId !== requestId) return
    errorMessage.value = error instanceof Error ? error.message : '数据暂时无法获取'
  } finally {
    if (currentRequestId === requestId) loading.value = false
  }
}

function startRefresh(): void {
  if (refreshTimer) clearInterval(refreshTimer)
  refreshTimer = setInterval(() => {
    if (open.value) void loadSnapshot()
  }, 60_000)
}

function stopRefresh(): void {
  if (refreshTimer) {
    clearInterval(refreshTimer)
    refreshTimer = null
  }
}

watch(open, (isOpen) => {
  if (isOpen) {
    void loadSnapshot()
    startRefresh()
  } else {
    stopRefresh()
  }
})

watch(() => authStore.user?.id, () => {
  userStats.value = null
  adminStats.value = null
  quotas.value = []
  if (open.value) void loadSnapshot()
})

onBeforeUnmount(() => {
  requestId++
  stopRefresh()
})
</script>

<style scoped>
.mascot-assistant {
  position: fixed;
  right: clamp(1rem, 2.2vw, 2.25rem);
  bottom: clamp(1rem, 2.2vw, 2.25rem);
  z-index: 70;
  display: flex;
  align-items: flex-end;
  gap: 0.8rem;
  pointer-events: none;
}

.mascot-assistant button,
.mascot-assistant section {
  pointer-events: auto;
}

.mascot-trigger,
.mascot-restore {
  position: relative;
  display: grid;
  place-items: center;
  width: 4.75rem;
  height: 4.75rem;
  overflow: hidden;
  border: 1px solid color-mix(in srgb, var(--ui-primary) 55%, var(--ui-border));
  border-radius: 1.65rem 1.65rem 1.65rem 0.5rem;
  background: linear-gradient(145deg, var(--ui-surface-raised), var(--ui-primary-soft));
  color: var(--ui-primary-hover);
  box-shadow: 0 18px 36px color-mix(in srgb, var(--ui-primary) 24%, transparent);
  transition: transform 180ms ease, box-shadow 180ms ease;
}
.mascot-trigger {
  width: 9rem;
  height: 12.9rem;
  overflow: visible;
  border: 0;
  border-radius: 0;
  background: transparent;
  box-shadow: none;
}
.mascot-mode-star-only .mascot-trigger {
  width: 4.75rem;
  height: 4.75rem;
  overflow: hidden;
  border: 1px solid color-mix(in srgb, var(--ui-primary) 55%, var(--ui-border));
  border-radius: 1.65rem 1.65rem 1.65rem 0.5rem;
  background: linear-gradient(145deg, var(--ui-surface-raised), var(--ui-primary-soft));
  box-shadow: 0 18px 36px color-mix(in srgb, var(--ui-primary) 24%, transparent);
}

.mascot-mode-star-only .mascot-trigger:hover,
.mascot-mode-star-only .mascot-trigger.is-open {
  box-shadow: 0 22px 42px color-mix(in srgb, var(--ui-primary) 34%, transparent);
}



.mascot-trigger:hover,
.mascot-restore:hover,
.mascot-trigger.is-open {
  transform: translateY(-5px) rotate(-2deg);
  box-shadow: 0 22px 42px color-mix(in srgb, var(--ui-primary) 34%, transparent);
}
.mascot-trigger:hover,
.mascot-trigger.is-open {
  box-shadow: none;
}


.mascot-trigger-orbit {
  position: absolute;
  display: none;
  inset: 0.38rem;
  border: 1px dashed color-mix(in srgb, var(--ui-accent) 75%, transparent);
  border-radius: 50%;
  transform: rotate(-20deg);
  opacity: 0.7;
}

.mascot-trigger-image {
  position: relative;
  z-index: 1;
  width: 100%;
  height: 100%;
  object-fit: contain;
  object-position: center bottom;
  filter: drop-shadow(0 8px 8px color-mix(in srgb, var(--ui-primary) 18%, transparent));
}

.mascot-panel {
  width: min(23rem, calc(100vw - 2rem));
  max-height: min(42rem, calc(100vh - 2rem));
  overflow: auto;
  border: 1px solid var(--ui-border-strong);
  border-radius: 1.6rem 1.6rem 0.55rem 1.6rem;
  background: color-mix(in srgb, var(--ui-surface) 94%, transparent);
  box-shadow: 0 24px 70px color-mix(in srgb, var(--ui-primary) 28%, var(--ui-overlay));
  backdrop-filter: blur(22px);
}

.mascot-panel-header,
.mascot-panel-heading,
.mascot-panel-actions,
.mascot-summary-row,
.mascot-quota-label,
.mascot-quick-actions {
  display: flex;
  align-items: center;
}

.mascot-panel-header {
  justify-content: space-between;
  gap: 0.8rem;
  padding: 1rem 1rem 0.8rem;
  border-bottom: 1px solid var(--ui-border);
}

.mascot-panel-heading {
  min-width: 0;
  gap: 0.7rem;
}

.mascot-panel-heading h2 {
  margin: 0.16rem 0 0;
  overflow: hidden;
  color: var(--ui-text);
  font-size: 0.98rem;
  font-weight: 800;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.mascot-panel-avatar {
  width: 2.7rem;
  height: 2.7rem;
  object-fit: contain;
  border-radius: 0.95rem;
  background: var(--ui-primary-soft);
}

.mascot-kicker,
.mascot-section-label,
.mascot-updated {
  color: var(--ui-text-muted);
  font-size: 0.68rem;
  font-weight: 800;
  letter-spacing: 0.12em;
  text-transform: uppercase;
}

.mascot-panel-actions {
  gap: 0.15rem;
}

.mascot-panel-actions button {
  display: grid;
  width: 2rem;
  height: 2rem;
  place-items: center;
  border-radius: 0.7rem;
  color: var(--ui-text-muted);
}

.mascot-panel-actions button:hover {
  background: var(--ui-primary-soft);
  color: var(--ui-primary-hover);
}

.mascot-panel-actions button:disabled {
  cursor: wait;
  opacity: 0.6;
}

.mascot-error,
.mascot-empty,
.mascot-loading {
  display: flex;
  align-items: center;
  gap: 0.55rem;
  margin: 0.85rem 1rem 0;
  padding: 0.7rem 0.8rem;
  border-radius: 0.85rem;
  background: var(--ui-danger-soft);
  color: var(--ui-danger);
  font-size: 0.78rem;
}

.mascot-empty,
.mascot-loading {
  justify-content: center;
  min-height: 7rem;
  background: var(--ui-primary-soft);
  color: var(--ui-text-secondary);
  text-align: center;
}

.mascot-loading-orbit {
  width: 1.2rem;
  height: 1.2rem;
  border: 2px solid var(--ui-border-strong);
  border-top-color: var(--ui-primary);
  border-radius: 50%;
  animation: mascot-spin 900ms linear infinite;
}

.mascot-metric-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0.55rem;
  padding: 0.9rem 1rem 0;
}

.mascot-metric {
  min-width: 0;
  padding: 0.72rem 0.8rem;
  border: 1px solid var(--ui-border);
  border-radius: 1rem;
  background: var(--ui-surface-raised);
}

.mascot-metric span,
.mascot-usage-strip span {
  display: block;
  color: var(--ui-text-muted);
  font-size: 0.7rem;
  font-weight: 700;
}

.mascot-metric strong,
.mascot-usage-strip strong {
  display: block;
  margin-top: 0.18rem;
  overflow: hidden;
  color: var(--ui-text);
  font-size: 1.18rem;
  font-weight: 900;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.mascot-metric-blue strong { color: var(--ui-primary-hover); }
.mascot-metric-gold strong { color: var(--ui-gold); }
.mascot-metric-purple strong { color: var(--ui-lilac); }
.mascot-metric-green strong { color: var(--ui-success); }

.mascot-usage-strip,
.mascot-summary-row {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 0.55rem;
  margin: 0.75rem 1rem 0;
  padding: 0.75rem 0;
  border-top: 1px dashed var(--ui-border);
  border-bottom: 1px dashed var(--ui-border);
}

.mascot-usage-strip strong { font-size: 0.9rem; }

.mascot-summary-row {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  color: var(--ui-text-secondary);
  font-size: 0.7rem;
}

.mascot-summary-row span {
  display: inline-flex;
  align-items: center;
  gap: 0.22rem;
}

.mascot-quotas {
  padding: 0.85rem 1rem 0;
}

.mascot-section-label { margin-bottom: 0.55rem; }

.mascot-quota-row + .mascot-quota-row { margin-top: 0.65rem; }

.mascot-quota-label {
  justify-content: space-between;
  gap: 0.6rem;
  color: var(--ui-text-secondary);
  font-size: 0.73rem;
}

.mascot-progress {
  height: 0.38rem;
  margin-top: 0.35rem;
  overflow: hidden;
  border-radius: 999px;
  background: var(--ui-primary-soft);
}

.mascot-progress span {
  display: block;
  height: 100%;
  border-radius: inherit;
  background: linear-gradient(90deg, var(--ui-primary), var(--ui-accent));
}

.mascot-quick-actions {
  flex-wrap: wrap;
  gap: 0.45rem;
  padding: 0.9rem 1rem 0.75rem;
}

.mascot-mode-switcher {
  display: flex;
  align-items: center;
  gap: 0.35rem;
  padding: 0.65rem 1rem 0;
  color: var(--ui-text-muted);
  font-size: 0.7rem;
}

.mascot-mode-switcher span {
  margin-right: auto;
  color: var(--ui-text-secondary);
  font-weight: 700;
}

.mascot-mode-switcher button {
  min-height: 1.75rem;
  padding: 0.22rem 0.5rem;
  border: 1px solid var(--ui-border);
  border-radius: 0.55rem;
  background: transparent;
  color: var(--ui-text-muted);
  font-size: 0.68rem;
  font-weight: 700;
}

.mascot-mode-switcher button.active,
.mascot-mode-switcher button:hover {
  border-color: var(--ui-primary);
  background: var(--ui-primary-soft);
  color: var(--ui-primary-hover);
}

.mascot-quick-actions button {
  display: inline-flex;
  align-items: center;
  gap: 0.3rem;
  min-height: 2rem;
  padding: 0.38rem 0.55rem;
  border: 1px solid var(--ui-border);
  border-radius: 0.65rem;
  background: var(--ui-surface-soft);
  color: var(--ui-text-secondary);
  font-size: 0.72rem;
  font-weight: 700;
}

.mascot-quick-actions button:hover {
  border-color: var(--ui-border-strong);
  color: var(--ui-primary-hover);
  transform: translateY(-1px);
}

.mascot-updated {
  padding: 0 1rem 0.85rem;
  letter-spacing: 0;
  text-transform: none;
}

.mascot-panel-enter-active,
.mascot-panel-leave-active { transition: opacity 180ms ease, transform 180ms ease; }
.mascot-panel-enter-from,
.mascot-panel-leave-to { opacity: 0; transform: translateY(0.6rem) scale(0.98); }

@keyframes mascot-spin { to { transform: rotate(360deg); } }

@media (max-width: 640px) {
  .mascot-assistant { right: 0.8rem; bottom: 0.8rem; }
  .mascot-trigger {
    width: 7.2rem;
    height: 10.5rem;
  }
  .mascot-mode-star-only .mascot-trigger {
    width: 3.7rem;
    height: 3.7rem;
  }

  .mascot-restore { width: 3.7rem; height: 3.7rem; border-radius: 1.2rem 1.2rem 1.2rem 0.45rem; }
  .mascot-panel { position: fixed; right: 0.8rem; bottom: 5.1rem; }
}

@media (prefers-reduced-motion: reduce) {
  .mascot-trigger:hover,
  .mascot-restore:hover,
  .mascot-trigger.is-open,
  .mascot-quick-actions button:hover { transform: none; }
  .mascot-loading-orbit { animation: none; }
}
</style>
