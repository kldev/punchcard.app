import { useQueryClient } from '@tanstack/react-query'
import type { GetMonthResponse } from '@/api/models'
import { cellKey, type CellView } from '@/components/hours/cell'
import { plusDays } from '@/lib/format'

/** Every day of a month ("2026-10-01" → 1 to 31 October). */
export function monthDays(month: string) {
  const days: string[] = []
  for (let d = month.slice(0, 7) + '-01'; d.startsWith(month.slice(0, 7)); d = plusDays(d, 1)) days.push(d)
  return days
}

/** After a decision or a comment: the waiting list and the months read again. */
export function useApprovalsChanged() {
  const client = useQueryClient()
  return () => client.invalidateQueries({ predicate: (q) => String(q.queryKey[0]).startsWith('/api/months') })
}

/** The month as a read-only sheet: rows by project, cells by day, entries saved since the last return marked. */
export function sheetOf(month: GetMonthResponse) {
  const entries = new Map(month.entries.map((e) => [cellKey(e.projectCode, e.day), e]))
  const rows = month.projects.map((p) => ({ code: p.projectCode, name: p.projectName }))
  const cell = (code: string, day: string): CellView => {
    const e = entries.get(cellKey(code, day))
    return {
      minutes: e ? Math.round(Number(e.hours) * 60) : 0,
      state: 'saved',
      closed: null,
      note: e?.note ?? undefined,
      // the API marks the entry, without the number before: the mark is what matters, the old number is not known
      changedFrom: e?.changedSinceReturn ? 0 : undefined,
    }
  }
  const changed = month.entries.filter((e) => e.changedSinceReturn)
  return { rows, cell, changed }
}

/** A month of the list as one key: the person and the month. */
export const monthId = (m: { employeeId: number | string; month: string }) => `${m.employeeId}|${m.month}`
