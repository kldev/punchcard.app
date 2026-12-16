import { addDays, format, getISOWeek, parseISO, startOfISOWeek } from 'date-fns'
import { enGB } from 'date-fns/locale'

// Dates are text: day "2026-10-09", month "2026-10". parseISO reads them as local time, so a day never shifts.

/** "2026-10-09" → "Fri 9 Oct 2026" */
export const day = (iso: string) => format(parseISO(iso), 'EEE d MMM yyyy', { locale: enGB })

/** "2026-10-09" → "9 Oct" */
export const shortDay = (iso: string) => format(parseISO(iso), 'd MMM', { locale: enGB })

/** "2025-02-01" with today in 2026 → "1 Feb 2025"; a day of today's year → "1 Feb". */
export const dayOfYear = (iso: string, today: string) =>
  iso.slice(0, 4) === today.slice(0, 4) ? shortDay(iso) : format(parseISO(iso), 'd MMM yyyy', { locale: enGB })

/** Date → "2026-10-09" */
export const toIsoDate = (date: Date) => format(date, 'yyyy-MM-dd')

/** ISO week number of a day. */
export const weekOf = (iso: string) => getISOWeek(parseISO(iso))

/** "2026-10-01" or "2026-10" → "October 2026" */
export const monthName = (month: string) => format(parseISO(month.length === 7 ? `${month}-01` : month), 'LLLL yyyy', { locale: enGB })

/** A time of the API (UTC, ISO) → "2 Oct, 09:15" in the browser's time zone. */
export const dayTime = (at: string) => format(parseISO(at), 'd MMM, HH:mm', { locale: enGB })

/** Hours as the API gives them (a number, or a string for a decimal) → "7:30", 0 → "0:00". */
export const hours = (value: number | string) => {
  const minutes = Math.round(Number(value) * 60)
  return `${Math.floor(minutes / 60)}:${String(minutes % 60).padStart(2, '0')}`
}

/** Monday to Sunday of the week that holds [iso]. */
export const weekDays = (iso: string) => {
  const monday = startOfISOWeek(parseISO(iso))
  return Array.from({ length: 7 }, (_, i) => toIsoDate(addDays(monday, i)))
}

/** [iso] moved by [days]. */
export const plusDays = (iso: string, days: number) => toIsoDate(addDays(parseISO(iso), days))

/** Minutes → "7:30"; 0 → "". Hours are kept as whole minutes, in steps of 15. */
export const hm = (minutes: number) => (minutes ? `${Math.floor(minutes / 60)}:${String(minutes % 60).padStart(2, '0')}` : '')

/** Minutes → "7:30", 0 → "0:00" - for totals that should show a zero. */
export const hmZero = (minutes: number) => hm(minutes) || '0:00'

export type ParsedHours = { ok: true; minutes: number } | { ok: false; reason: string }

/**
 * "8", "7:30", "7,5", "7.5" mean the same; steps of 15 minutes; empty or 0 clears the cell. The API checks the same
 * (51001, CellHours in src/Punchcard.Api); the page says it while typing.
 */
export function parseHours(text: string): ParsedHours {
  const t = text.trim()
  if (t === '' || t === '0') return { ok: true, minutes: 0 }
  let minutes: number
  const colon = /^(\d{1,2}):(\d{2})$/.exec(t)
  if (colon) minutes = Number(colon[1]) * 60 + Number(colon[2])
  else if (/^\d{1,2}([.,]\d{1,2})?$/.test(t)) minutes = Math.round(Number(t.replace(',', '.')) * 60)
  else return { ok: false, reason: 'Type hours like 8, 7:30 or 7,5.' }
  if (minutes % 15 !== 0) return { ok: false, reason: `Hours go in steps of 15 minutes: 7:15 or 7:30, not ${t}.` }
  if (minutes > 24 * 60) return { ok: false, reason: 'A day has at most 24 hours.' }
  return { ok: true, minutes }
}

/** Two initials of a name or a username: "Anna Nowak" and "anna.nowak" both give "AN". */
export const initialsOf = (name: string) =>
  name
    .split(/[\s.]+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((w) => w[0].toUpperCase())
    .join('')
