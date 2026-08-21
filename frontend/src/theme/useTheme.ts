import { computed, readonly, ref } from 'vue'
import { setStoredTheme } from './preferences'

export type AppTheme = 'light' | 'dark'

const theme = ref<AppTheme>('light')
let initialized = false

function getStoredTheme(): AppTheme {
  if (typeof window === 'undefined') return 'light'
  return window.localStorage.getItem('theme') === 'dark' ? 'dark' : 'light'
}

export function setTheme(nextTheme: AppTheme, persist = true) {
  theme.value = nextTheme

  if (typeof document !== 'undefined') {
    document.documentElement.dataset.theme = nextTheme
    document.documentElement.classList.toggle('dark', nextTheme === 'dark')
  }

  if (persist && typeof window !== 'undefined') {
    window.localStorage.setItem('theme', nextTheme)
    setStoredTheme(nextTheme)
  }
}

export function initializeTheme() {
  if (initialized) return theme.value
  initialized = true
  // 将首次访问的浅色偏好写入本地，兼容旧版侧栏主题切换逻辑。
  setTheme(getStoredTheme(), true)
  return theme.value
}

export function useTheme() {
  initializeTheme()

  return {
    theme: readonly(theme),
    isDark: computed(() => theme.value === 'dark'),
    setTheme,
    toggleTheme: () => setTheme(theme.value === 'dark' ? 'light' : 'dark')
  }
}
