export type ThemeModuleIconName =
  | 'dashboard'
  | 'upstreams'
  | 'routing'
  | 'users'
  | 'usage'
  | 'logs'
  | 'settings'
  | 'security'

const moduleIconNames: ThemeModuleIconName[] = [
  'dashboard',
  'upstreams',
  'routing',
  'users',
  'usage',
  'logs',
  'settings',
  'security',
]

export function themeModuleIcon(name: ThemeModuleIconName): string {
  return `/assets/theme/module-icons/${name}.png`
}

/**
 * 页面头部和侧栏使用同一套路由到主题图标的规则，避免一个页面出现多套角色图标。
 */
export function themeModuleIconForRoute(pathname: string): string {
  const path = pathname.toLowerCase()

  if (path.includes('/settings')) return themeModuleIcon('settings')
  if (path.includes('/audit') || path.includes('/ops') || path.includes('/logs') || path.includes('/announcements')) {
    return themeModuleIcon('logs')
  }
  if (path.includes('/usage') || path.includes('/orders') || path.includes('/purchase')) {
    return themeModuleIcon('usage')
  }
  if (path.includes('/key') || path.includes('/security') || path.includes('/groups')) {
    return themeModuleIcon('security')
  }
  if (path.includes('/user') || path.includes('/profile') || path.includes('/affiliate')) {
    return themeModuleIcon('users')
  }
  if (path.includes('/account') || path.includes('/proxy') || path.includes('/monitor')) {
    return themeModuleIcon('upstreams')
  }
  if (path.includes('/channel') || path.includes('/route')) {
    return themeModuleIcon('routing')
  }

  return themeModuleIcon('dashboard')
}

export function isThemeModuleIconName(value: string): value is ThemeModuleIconName {
  return moduleIconNames.includes(value as ThemeModuleIconName)
}
