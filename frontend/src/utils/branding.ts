import { sanitizeUrl } from '@/utils/url'

export const THEME_BRAND_LOGO = '/assets/theme/brand-mascot.png'

const THEME_BRAND_NAMES = new Set(['', 'Sub2API', 'API2API', '星轨漫游'])

/**
 * 星轨漫游主题使用独立品牌徽章，避免把某个业务模块图标误当成站点 Logo。
 * 自定义站点名称仍保留管理员配置的自定义 Logo。
 */
export function resolveThemeBrandLogo(configuredLogo: string, siteName = ''): string {
  const normalizedName = siteName.trim()
  if (THEME_BRAND_NAMES.has(normalizedName)) return THEME_BRAND_LOGO
  return configuredLogo || THEME_BRAND_LOGO
}

export function updateFavicon(logoUrl: string): void {
  const sanitizedLogoUrl = sanitizeUrl(logoUrl, {
    allowRelative: true,
    allowDataUrl: true,
  })
  const resolvedLogoUrl = sanitizedLogoUrl || THEME_BRAND_LOGO

  let link = document.querySelector<HTMLLinkElement>('link[rel="icon"]')
  if (!link) {
    link = document.createElement('link')
    link.rel = 'icon'
    document.head.appendChild(link)
  }

  const logoPath = resolvedLogoUrl.split('?')[0].toLowerCase()
  link.type = logoPath.endsWith('.svg')
    ? 'image/svg+xml'
    : logoPath.endsWith('.png') ? 'image/png' : logoPath.endsWith('.webp') ? 'image/webp' : 'image/x-icon'
  link.href = resolvedLogoUrl
}
