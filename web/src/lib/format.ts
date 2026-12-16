import { format, getISOWeek, parseISO } from 'date-fns'
import { enGB } from 'date-fns/locale'

// Dates are text: day "2026-10-09", month "2026-10". parseISO reads them as local time, so a day never shifts.

/** "2026-10-09" → "Fri 9 Oct 2026" */
export const day = (iso: string) => format(parseISO(iso), 'EEE d MMM yyyy', { locale: enGB })

/** "2026-10-09" → "9 Oct" */
export const shortDay = (iso: string) => format(parseISO(iso), 'd MMM', { locale: enGB })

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
