<template>
  <BaseDialog
    :show="show"
    :title="t('upstreamQuotas.admin.title')"
    width="wide"
    @close="$emit('close')"
  >
    <div v-if="user" class="space-y-5">
      <div class="quota-access-intro rounded-2xl border p-4">
        <p class="font-semibold">{{ t('upstreamQuotas.admin.description', { name: user.username || user.email }) }}</p>
        <p class="mt-1 text-xs text-gray-500 dark:text-gray-400">{{ t('upstreamQuotas.admin.privacy') }}</p>
      </div>

      <label class="quota-access-toggle flex cursor-pointer items-center justify-between gap-4 rounded-2xl border p-4">
        <span>
          <span class="block font-semibold">{{ t('upstreamQuotas.admin.enable') }}</span>
          <span class="mt-1 block text-xs text-gray-500 dark:text-gray-400">
            {{ enabled ? t('common.enabled') : t('common.disabled') }}
          </span>
        </span>
        <input v-model="enabled" type="checkbox" class="h-5 w-5 rounded border-gray-300 text-primary-600 focus:ring-primary-500" />
      </label>

      <div :class="{ 'pointer-events-none opacity-45': !enabled }" class="space-y-3 transition-opacity">
        <div class="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div class="relative flex-1">
            <Icon name="search" size="md" class="absolute left-3 top-1/2 -translate-y-1/2 text-gray-400" />
            <input v-model="search" type="search" class="input pl-10" :placeholder="t('upstreamQuotas.admin.search')" />
          </div>
          <div class="flex items-center gap-2">
            <span class="quota-selected rounded-full px-3 py-2 text-xs font-bold">
              {{ t('upstreamQuotas.admin.selected', { count: selectedIds.length }) }}
            </span>
            <button type="button" class="btn btn-secondary text-sm" @click="toggleVisibleAccounts">
              {{ allVisibleSelected ? t('common.none') : t('common.selectAll') }}
            </button>
          </div>
        </div>

        <div v-if="loading" class="grid gap-3 py-2 sm:grid-cols-2">
          <div v-for="index in 6" :key="index" class="h-20 animate-pulse rounded-2xl bg-gray-100 dark:bg-dark-700"></div>
        </div>
        <div v-else-if="filteredAccounts.length === 0" class="rounded-2xl border border-dashed p-8 text-center text-sm text-gray-500">
          {{ t('upstreamQuotas.admin.noAccounts') }}
        </div>
        <div v-else class="quota-account-grid grid max-h-[410px] gap-3 overflow-y-auto pr-1 sm:grid-cols-2">
          <label
            v-for="account in filteredAccounts"
            :key="account.id"
            class="quota-account-choice flex cursor-pointer items-center gap-3 rounded-2xl border p-3 transition"
            :class="{ 'quota-account-choice-selected': selectedIds.includes(account.id) }"
          >
            <input
              :checked="selectedIds.includes(account.id)"
              type="checkbox"
              class="h-4 w-4 rounded border-gray-300 text-primary-600 focus:ring-primary-500"
              @change="toggleAccount(account.id)"
            />
            <div class="min-w-0 flex-1">
              <div class="flex items-center justify-between gap-2">
                <p class="truncate text-sm font-bold" :title="account.name">{{ account.name }}</p>
                <span class="quota-platform rounded-full px-2 py-0.5 text-[10px] font-bold uppercase">{{ account.platform }}</span>
              </div>
              <div class="mt-1 flex items-center gap-2 text-[11px] text-gray-500 dark:text-gray-400">
                <span>#{{ account.id }}</span>
                <span>·</span>
                <span>{{ account.status }}</span>
                <span>·</span>
                <span>{{ account.schedulable ? t('upstreamQuotas.statusNormal') : t('upstreamQuotas.statusPaused') }}</span>
              </div>
            </div>
          </label>
        </div>
      </div>
    </div>

    <template #footer>
      <div class="flex justify-end gap-3">
        <button type="button" class="btn btn-secondary" @click="$emit('close')">{{ t('common.cancel') }}</button>
        <button type="button" class="btn btn-primary" :disabled="loading || submitting" @click="save">
          {{ submitting ? t('common.saving') : t('common.save') }}
        </button>
      </div>
    </template>
  </BaseDialog>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseDialog from '@/components/common/BaseDialog.vue'
import Icon from '@/components/icons/Icon.vue'
import { adminAPI } from '@/api/admin'
import { useAppStore } from '@/stores/app'
import { extractApiErrorMessage } from '@/utils/apiError'
import type { Account, AdminUser } from '@/types'

const props = defineProps<{ show: boolean; user: AdminUser | null }>()
const emit = defineEmits(['close', 'success'])
const { t } = useI18n()
const appStore = useAppStore()

const loading = ref(false)
const submitting = ref(false)
const enabled = ref(false)
const selectedIds = ref<number[]>([])
const accounts = ref<Account[]>([])
const search = ref('')

const filteredAccounts = computed(() => {
  const keyword = search.value.trim().toLowerCase()
  if (!keyword) return accounts.value
  return accounts.value.filter((account) =>
    account.name.toLowerCase().includes(keyword) ||
    account.platform.toLowerCase().includes(keyword) ||
    String(account.id).includes(keyword)
  )
})

async function loadAllAccounts(): Promise<Account[]> {
  const filters = { lite: 'true', sort_by: 'name', sort_order: 'asc' as const }
  const firstPage = await adminAPI.accounts.list(1, 100, filters)
  const pageCount = Math.max(1, firstPage.pages || Math.ceil(firstPage.total / 100))
  if (pageCount === 1) return firstPage.items || []

  const rest = await Promise.all(
    Array.from({ length: pageCount - 1 }, (_, index) =>
      adminAPI.accounts.list(index + 2, 100, filters)
    )
  )
  return [firstPage, ...rest].flatMap((page) => page.items || [])
}

const allVisibleSelected = computed(() =>
  filteredAccounts.value.length > 0 && filteredAccounts.value.every((account) => selectedIds.value.includes(account.id))
)

function toggleAccount(accountId: number) {
  selectedIds.value = selectedIds.value.includes(accountId)
    ? selectedIds.value.filter((id) => id !== accountId)
    : [...selectedIds.value, accountId].sort((a, b) => a - b)
}

function toggleVisibleAccounts() {
  const visibleIds = filteredAccounts.value.map((account) => account.id)
  if (allVisibleSelected.value) {
    const visibleSet = new Set(visibleIds)
    selectedIds.value = selectedIds.value.filter((id) => !visibleSet.has(id))
    return
  }
  selectedIds.value = Array.from(new Set([...selectedIds.value, ...visibleIds])).sort((a, b) => a - b).slice(0, 100)
}

async function load() {
  if (!props.user) return
  loading.value = true
  search.value = ''
  try {
    const [access, accountPage] = await Promise.all([
      adminAPI.users.getUpstreamQuotaAccess(props.user.id),
      loadAllAccounts(),
    ])
    enabled.value = access.enabled
    selectedIds.value = [...access.account_ids]
    accounts.value = accountPage
  } catch (error: unknown) {
    appStore.showError(extractApiErrorMessage(error, t('upstreamQuotas.admin.loadFailed')))
    emit('close')
  } finally {
    loading.value = false
  }
}

async function save() {
  if (!props.user) return
  submitting.value = true
  try {
    await adminAPI.users.updateUpstreamQuotaAccess(props.user.id, {
      enabled: enabled.value,
      account_ids: enabled.value ? selectedIds.value : [],
    })
    appStore.showSuccess(t('upstreamQuotas.admin.saved'))
    emit('success')
    emit('close')
  } catch (error: unknown) {
    appStore.showError(extractApiErrorMessage(error, t('upstreamQuotas.admin.saveFailed')))
  } finally {
    submitting.value = false
  }
}

watch(() => props.show, (show) => {
  if (show) load()
})
</script>

<style scoped>
.quota-access-intro,
.quota-access-toggle,
.quota-account-choice {
  border-color: color-mix(in srgb, var(--ui-primary) 18%, var(--ui-border));
  background: color-mix(in srgb, var(--ui-surface-raised) 88%, transparent);
}
.quota-account-choice:hover,
.quota-account-choice-selected {
  border-color: color-mix(in srgb, var(--ui-primary) 56%, var(--ui-border));
  background: color-mix(in srgb, var(--ui-primary) 10%, var(--ui-surface-raised));
  box-shadow: 0 10px 26px color-mix(in srgb, var(--ui-primary) 11%, transparent);
}
.quota-selected,
.quota-platform {
  color: var(--ui-primary);
  background: color-mix(in srgb, var(--ui-primary) 13%, transparent);
}
.quota-account-grid { scrollbar-color: color-mix(in srgb, var(--ui-primary) 38%, transparent) transparent; }
</style>
