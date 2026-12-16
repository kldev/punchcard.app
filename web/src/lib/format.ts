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
