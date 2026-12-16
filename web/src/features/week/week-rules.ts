import type { GetWeekMonth, GetWeekRow } from '@/api/models'
import type { ClosedReason } from '@/components/hours/cell'

/** The month of a day of the week ("2026-10-09" → October 2026), with its status and version. */
export const monthOf = (months: GetWeekMonth[], day: string) => months.find((m) => m.first.slice(0, 7) === day.slice(0, 7))

/**
 * Why a cell is closed, from what GET /api/my/weeks/{day} gives: the rules of app.hours_week_save shown before saving.
 * The project's status is today's, and employment is not in the answer: the API stays the judge (51006, 51009).
 */
export function closedReason(row: GetWeekRow, day: string, today: string, months: GetWeekMonth[]): ClosedReason | null {
  const status = monthOf(months, day)?.status
  if (status === 'approved') return 'month approved'
  if (status === 'submitted') return 'month sent'
  if (day > today) return 'future'
  if (!row.assigned.some((a) => a.from <= day && (a.to === null || a.to >= day))) return 'outside assignment'
  if (row.projectStatus !== 'active') return 'project not active'
  return null
}
