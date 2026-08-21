<template>
  <BaseDialog
    :show="show"
    :title="t('upstreamQuotas.admin.bulkTitle')"
    width="wide"
    @close="emit('close')"
  >
    <div class="space-y-5">
      <div class="quota-access-intro rounded-2xl border p-4">
        <p class="font-semibold">
          {{ t('upstreamQuotas.admin.bulkDescription', { count: selectedUserIds.length }) }}
        </p>
        <p class="mt-1 text-xs text-gray-500 dark:text-gray-400">
          {{ t('upstreamQuotas.admin.bulkOverwrite') }}
        </p>
      </div>

      <div class="grid gap-4 lg:grid-cols-[minmax(260px,0.8fr)_minmax(360px,1.2fr)]">
        <section class="space-y-3">
          <div class="flex items-center justify-between gap-3">
            <div>
              <h3 class="text-sm font-semibold text-gray-900 dark:text-white">
                {{ t('upstreamQuotas.admin.bulkUsers') }}
              </h3>
              <p class="text-xs text-gray-500 dark:text-gray-400">
                {{ t('upstreamQuotas.admin.bulkUsersHint') }}
              </p>
            </div>
            <span class="quota-selected rounded-full px-3 py-2 text-xs font-bold">
              {{ t('upstreamQuotas.admin.bulkSelectedUsers', { count: selectedUserIds.length }) }}
            </span>
          </div>

          <div class="flex gap-2">
            <button
              type="button"
              class="btn btn-secondary flex-1 text-sm"
              :disabled="selectedUsers.length === 0"
              @click="toggleAllUsers"
            >
              {{ allUsersSelected ? t('common.none') : t('common.selectAll') }}
            </button>
            <button
              type="button"
              class="btn btn-secondary text-sm"
              :disabled="selectedUserIds.length === 0"
              @click="selectedUserIds = []"
            >
              {{ t('common.clear') }}
            </button>
          </div>

          <div class="quota-user-list max-h-[300px] space-y-2 overflow-y-auto pr-1">
            <label
              v-for="user in selectedUsers"
              :key="user.id"
              class="quota-user-choice flex cursor-pointer items-center gap-3 rounded-2xl border p-3 transition"
              :class="{ 'quota-user-choice-selected': selectedUserIds.includes(user.id) }"
            >
              <input
                :checked="selectedUserIds.includes(user.id)"
                type="checkbox"
                class="h-4 w-4 rounded border-gray-300 text-primary-600 focus:ring-primary-500"
                @change="toggleUser(user.id)"
              />
              <div class="min-w-0">
                <p class="truncate text-sm font-bold" :title="user.username || user.email">
                  {{ user.username || user.email }}
                </p>
                <p class="truncate text-[11px] text-gray-500 dark:text-gray-400">
                  {{ user.email }} · #{{ user.id }}
                </p>
              </div>
            </label>
          </div>
        </section>

        <section class="space-y-3">
          <label class="quota-access-toggle flex cursor-pointer items-center justify-between gap-4 rounded-2xl border p-4">
            <span>
              <span class="block font-semibold">{{ t('upstreamQuotas.admin.enable') }}</span>
              <span class="mt-1 block text-xs text-gray-500 dark:text-gray-400">
                {{ enabled ? t('common.enabled') : t('common.disabled') }}
              </span>
            </span>
            <input
              v-model="enabled"
              type="checkbox"
              class="h-5 w-5 rounded border-gray-300 text-primary-600 focus:ring-primary-500"
            />
          </label>

          <div :class="{ 'pointer-events-none opacity-45': !enabled }" class="space-y-3 transition-opacity">
            <div class="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
              <div>
                <h3 class="text-sm font-semibold text-gray-900 dark:text-white">
                  {{ t('upstreamQuotas.admin.bulkAccounts') }}
                </h3>
                <p class="text-xs text-gray-500 dark:text-gray-400">
                  {{ t('upstreamQuotas.admin.bulkAccountsHint') }}
                </p>
              </div>
              <span class="quota-selected rounded-full px-3 py-2 text-xs font-bold">
                {{ t('upstreamQuotas.admin.selected', { count: selectedAccountIds.length }) }}
              </span>
            </div>

            <div class="flex flex-col gap-2 sm:flex-row">
              <div class="relative flex-1">
                <Icon name="search" size="md" class="absolute left-3 top-1/2 -translate-y-1/2 text-gray-400" />
                <input
                  v-model="search"
                  type="search"
                  class="input pl-10"
                  :placeholder="t('upstreamQuotas.admin.search')"
                />
              </div>
              <button type="button" class="btn btn-secondary text-sm" @click="toggleVisibleAccounts">
                {{ allVisibleAccountsSelected ? t('common.none') : t('common.selectAll') }}
              </button>
            </div>

            <div v-if="loading" class="grid gap-3 py-2 sm:grid-cols-2">
              <div v-for="index in 6" :key="index" class="h-20 animate-pulse rounded-2xl bg-gray-100 dark:bg-dark-700"></div>
            </div>
            <div v-else-if="filteredAccounts.length === 0" class="rounded-2xl border border-dashed p-8 text-center text-sm text-gray-500">
              {{ t('upstreamQuotas.admin.noAccounts') }}
            </div>
            <div v-else class="quota-account-grid grid max-h-[300px] gap-3 overflow-y-auto pr-1 sm:grid-cols-2">
              <label
                v-for="account in filteredAccounts"
                :key="account.id"
                class="quota-account-choice flex cursor-pointer items-center gap-3 rounded-2xl border p-3 transition"
                :class="{ 'quota-account-choice-selected': selectedAccountIds.includes(account.id) }"
              >
                <input
                  :checked="selectedAccountIds.includes(account.id)"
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
        </section>
      </div>

      <p v-if="enabled && selectedAccountIds.length === 0" class="text-xs text-amber-600 dark:text-amber-400">
        {{ t('upstreamQuotas.admin.bulkNoAccountWarning') }}
      </p>
    </div>

    <template #footer>
      <div class="flex justify-end gap-3">
        <button type="button" class="btn btn-secondary" @click="emit('close')">{{ t('common.cancel') }}</button>
        <button type="button" class="btn btn-primary" :disabled="!canSubmit" @click="save">
          {{ submitting ? t('common.saving') : t('upstreamQuotas.admin.bulkSave') }}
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
import type { Account } from '@/types'

interface BulkQuotaUser {
  id: number
  email: string
  username?: string | null
}

const props = defineProps<{
  show: boolean
  selectedUsers: BulkQuotaUser[]
}>()

const emit = defineEmits<{
  close: []
  success: [affected: number]
}>()

const { t } = useI18n()
const appStore = useAppStore()
const loading = ref(false)
const submitting = ref(false)
const enabled = ref(true)
const search = ref('')
const accounts = ref<Account[]>([])
const selectedAccountIds = ref<number[]>([])
const selectedUserIds = ref<number[]>([])
const MAX_USERS = 500

const filteredAccounts = computed(() => {
  const keyword = search.value.trim().toLowerCase()
  if (!keyword) return accounts.value
  return accounts.value.filter((account) =>
    account.name.toLowerCase().includes(keyword)
    || account.platform.toLowerCase().includes(keyword)
    || String(account.id).includes(keyword)
  )
})

const allUsersSelected = computed(() =>
  props.selectedUsers.length > 0
  && props.selectedUsers.every((user) => selectedUserIds.value.includes(user.id))
)

const allVisibleAccountsSelected = computed(() =>
  filteredAccounts.value.length > 0
  && filteredAccounts.value.every((account) => selectedAccountIds.value.includes(account.id))
)

const canSubmit = computed(() =>
  selectedUserIds.value.length > 0
  && selectedUserIds.value.length <= MAX_USERS
  && !submitting.value
)

function toggleUser(userId: number) {
  selectedUserIds.value = selectedUserIds.value.includes(userId)
    ? selectedUserIds.value.filter((id) => id !== userId)
    : [...selectedUserIds.value, userId]
}

function toggleAllUsers() {
  selectedUserIds.value = allUsersSelected.value
    ? []
    : props.selectedUsers.map((user) => user.id).slice(0, MAX_USERS)
}

function toggleAccount(accountId: number) {
  selectedAccountIds.value = selectedAccountIds.value.includes(accountId)
    ? selectedAccountIds.value.filter((id) => id !== accountId)
    : [...selectedAccountIds.value, accountId].sort((a, b) => a - b)
}

function toggleVisibleAccounts() {
  const visibleIds = filteredAccounts.value.map((account) => account.id)
  if (allVisibleAccountsSelected.value) {
    const visibleSet = new Set(visibleIds)
    selectedAccountIds.value = selectedAccountIds.value.filter((id) => !visibleSet.has(id))
    return
  }
  selectedAccountIds.value = Array.from(new Set([...selectedAccountIds.value, ...visibleIds]))
    .sort((a, b) => a - b)
    .slice(0, 100)
}

async function loadAllAccounts(): Promise<Account[]> {
  const filters = { lite: 'true', sort_by: 'name', sort_order: 'asc' as const }
  const firstPage = await adminAPI.accounts.list(1, 100, filters)
  const pageCount = Math.max(1, firstPage.pages || Math.ceil(firstPage.total / 100))
  if (pageCount === 1) return firstPage.items || []
  const rest = await Promise.all(
    Array.from({ length: pageCount - 1 }, (_, index) => adminAPI.accounts.list(index + 2, 100, filters))
  )
  return [firstPage, ...rest].flatMap((page) => page.items || [])
}

function reset() {
  enabled.value = true
  search.value = ''
  selectedAccountIds.value = []
  selectedUserIds.value = props.selectedUsers.map((user) => user.id).slice(0, MAX_USERS)
  submitting.value = false
}

async function load() {
  reset()
  loading.value = true
  try {
    accounts.value = await loadAllAccounts()
  } catch (error: unknown) {
    appStore.showError(extractApiErrorMessage(error, t('upstreamQuotas.admin.loadFailed')))
  } finally {
    loading.value = false
  }
}

async function save() {
  if (!canSubmit.value) return
  const confirmed = window.confirm(t('upstreamQuotas.admin.bulkConfirm', { count: selectedUserIds.value.length }))
  if (!confirmed) return

  submitting.value = true
  try {
    const results = await Promise.allSettled(
      selectedUserIds.value.map((userId) => adminAPI.users.updateUpstreamQuotaAccess(userId, {
        enabled: enabled.value,
        account_ids: enabled.value ? selectedAccountIds.value : []
      }))
    )
    const affected = results.filter((result) => result.status === 'fulfilled').length
    const failed = results.length - affected
    if (failed > 0) {
      appStore.showError(t('upstreamQuotas.admin.bulkPartial', { success: affected, failed }))
    } else {
      appStore.showSuccess(t('upstreamQuotas.admin.bulkSaved', { count: affected }))
    }
    emit('success', affected)
    emit('close')
  } catch (error: unknown) {
    appStore.showError(extractApiErrorMessage(error, t('upstreamQuotas.admin.bulkSaveFailed')))
  } finally {
    submitting.value = false
  }
}

watch(() => props.show, (show) => {
  if (show) void load()
})
</script>

<style scoped>
.quota-access-intro,
.quota-access-toggle,
.quota-account-choice,
.quota-user-choice {
  border-color: color-mix(in srgb, var(--ui-primary) 18%, var(--ui-border));
  background: color-mix(in srgb, var(--ui-surface-raised) 88%, transparent);
}
.quota-account-choice:hover,
.quota-account-choice-selected,
.quota-user-choice:hover,
.quota-user-choice-selected {
  border-color: color-mix(in srgb, var(--ui-primary) 56%, var(--ui-border));
  background: color-mix(in srgb, var(--ui-primary) 10%, var(--ui-surface-raised));
  box-shadow: 0 10px 26px color-mix(in srgb, var(--ui-primary) 11%, transparent);
}
.quota-selected,
.quota-platform {
  color: var(--ui-primary);
  background: color-mix(in srgb, var(--ui-primary) 13%, transparent);
}
.quota-account-grid,
.quota-user-list {
  scrollbar-color: color-mix(in srgb, var(--ui-primary) 38%, transparent) transparent;
}
</style>
