import { toast } from 'sonner'
import { useSaveWeek } from '@/api/endpoints/hours/hours'
import { ApiError } from '@/api/mutator'
import { useMonthChanged } from '@/features/months/months-data'
import { showError } from '@/lib/errors'
import type { useWeekSheet } from './useWeekSheet'

/**
 * Save of the sheet: all changed cells at once (PUT /api/my/weeks/{day}, all or nothing). On success the week, the
 * months and the reports are read again before the drafts go, so the sums never jump back. A refusal goes to its cells;
 * a conflict or a month sent elsewhere reads the week again and keeps what was typed.
 */
export function useSaveSheet(monday: string, sheet: ReturnType<typeof useWeekSheet>) {
  const save = useSaveWeek()
  const changed = useMonthChanged()

  function run() {
    if (sheet.changes === 0) return void toast.info('Nothing changed - nothing written.')
    if (sheet.invalid) return void toast.error('Fix the cells marked red first.')
    const count = sheet.changes
    save.mutate(
      { day: monday, data: { cells: sheet.toCells() } },
      {
        onSuccess: async () => {
          await changed()
          sheet.clear()
          toast.success(`Saved ${count === 1 ? '1 cell' : `${count} cells`}.`)
        },
        onError: async (error) => {
          if (!(error instanceof ApiError) || error.problems.length === 0) return showError(error)
          const general = sheet.refuse(error.problems)
          if (error.problems.some((p) => p.number === 51906 || p.number === 51901)) await changed()
          toast.error('Nothing saved.', { description: general.map((p) => p.detail).join('\n') || 'See the marked cells.' })
        },
      },
    )
  }

  return { run, busy: save.isPending }
}
