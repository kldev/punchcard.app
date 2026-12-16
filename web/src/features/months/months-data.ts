import { useQueryClient } from '@tanstack/react-query'
import { endOfMonth, format, parseISO } from 'date-fns'

/** The first and the last day of a month ("2026-10-01"), for reports of that month. */
export const periodOf = (month: string) => ({ From: month, To: format(endOfMonth(parseISO(month)), 'yyyy-MM-dd') })

/** "2026-10-01" → "2026-10": a month in the address (/months?month=2026-10). */
export const monthParam = (month: string) => month.slice(0, 7)

/**
 * After an action on a month or a comment: every read of one's own months, weeks and hours again (the list, the month,
 * the report by week, the week sheet), so the status and the version are the server's.
 */
export function useMonthChanged() {
  const client = useQueryClient()
  return () =>
    client.invalidateQueries({
      predicate: (q) => {
        const key = String(q.queryKey[0])
        return key.startsWith('/api/my/months') || key.startsWith('/api/my/weeks') || key.startsWith('/api/reports/my-hours')
      },
    })
}
