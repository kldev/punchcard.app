/** "Chrome on Windows" from a User-Agent header: enough to recognise one's own browsers, not a full parser. */
export function deviceOf(userAgent: string | null) {
  if (!userAgent) return { name: 'Unknown browser', phone: false }
  const browser = /Edg\//.test(userAgent)
    ? 'Edge'
    : /Firefox\//.test(userAgent)
      ? 'Firefox'
      : /Chrome\//.test(userAgent)
        ? 'Chrome'
        : /Safari\//.test(userAgent)
          ? 'Safari'
          : 'A browser'
  const system = /iPhone|iPad/.test(userAgent)
    ? 'iPhone'
    : /Android/.test(userAgent)
      ? 'Android'
      : /Windows/.test(userAgent)
        ? 'Windows'
        : /Mac OS X/.test(userAgent)
          ? 'macOS'
          : /Linux/.test(userAgent)
            ? 'Linux'
            : null
  return { name: system ? `${browser} on ${system}` : browser, phone: /iPhone|Android/.test(userAgent) }
}
