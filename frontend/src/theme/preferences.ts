import { computed, readonly, ref } from 'vue'

export type MascotMode = 'visible' | 'star-only' | 'hidden'

export interface ThemePreferences {
  theme: 'light' | 'dark'
  mascotMode: MascotMode
  sceneMode: 'semantic'
}

export const THEME_PREFERENCES_KEY = 'star-route-ui-preferences:v1'

const defaults: ThemePreferences = {
  theme: 'light',
  mascotMode: 'visible',
  sceneMode: 'semantic'
}

const preferences = ref<ThemePreferences>({ ...defaults })
let initialized = false

function readPreferences(): ThemePreferences {
  if (typeof window === 'undefined') return { ...defaults }

  try {
    const parsed = JSON.parse(window.localStorage.getItem(THEME_PREFERENCES_KEY) || '{}') as Partial<ThemePreferences>
    return {
      theme: parsed.theme === 'dark' ? 'dark' : 'light',
      mascotMode:
        parsed.mascotMode === 'hidden' || parsed.mascotMode === 'star-only'
          ? parsed.mascotMode
          : 'visible',
      sceneMode: 'semantic'
    }
  } catch {
    return { ...defaults }
  }
}

function persistPreferences(next: ThemePreferences): void {
  if (typeof window === 'undefined') return
  window.localStorage.setItem(THEME_PREFERENCES_KEY, JSON.stringify(next))
}

export function initializeThemePreferences(): ThemePreferences {
  if (!initialized) {
    initialized = true
    preferences.value = readPreferences()
  }
  return preferences.value
}

export function setMascotMode(mode: MascotMode): void {
  initializeThemePreferences()
  preferences.value = { ...preferences.value, mascotMode: mode }
  persistPreferences(preferences.value)
}

export function setStoredTheme(theme: 'light' | 'dark'): void {
  initializeThemePreferences()
  preferences.value = { ...preferences.value, theme }
  persistPreferences(preferences.value)
}

export function useThemePreferences() {
  initializeThemePreferences()

  return {
    preferences: readonly(preferences),
    mascotMode: computed(() => preferences.value.mascotMode),
    setMascotMode,
    setStoredTheme
  }
}
