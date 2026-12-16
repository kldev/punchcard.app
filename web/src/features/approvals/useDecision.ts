import { toast } from 'sonner'
import { useApproveMonth, useCommentOnMonth, useReturnMonth } from '@/api/endpoints/months/months'
import type { GetMonthResponse } from '@/api/models'
import { ApiError } from '@/api/mutator'
import { showError } from '@/lib/errors'
import { monthName } from '@/lib/format'
import { useApprovalsChanged } from './approvals-data'

/**
 * Approve, return (a comment is required) or only comment on a month, with the version the dialog read. A month changed
 * meanwhile (51902: taken back or decided by somebody else) is read again and said so.
 */
export function useDecision(month: GetMonthResponse | undefined, onDone: () => void) {
  const approve = useApproveMonth()
  const ret = useReturnMonth()
  const comment = useCommentOnMonth()
  const changed = useApprovalsChanged()

  const onError = async (error: unknown) => {
    if (error instanceof ApiError && error.problems.some((p) => p.number === 51902)) {
      await changed()
      toast.error('The month changed meanwhile - it was taken back or decided already. It is read again.')
    } else showError(error)
  }

  function decide(action: 'approve' | 'return', text: string) {
    if (!month) return
    const vars = { employeeId: Number(month.employeeId), month: month.month, data: { rowVersion: month.rowVersion, comment: text || null } }
    const what = `${month.employeeName} · ${monthName(month.month)}`
    const onSuccess = async () => {
      await changed()
      toast.success(`${what}: ${action === 'approve' ? 'approved' : 'returned'}${text ? ' with your comment' : ''}.`)
      onDone()
    }
    if (action === 'approve') approve.mutate(vars, { onSuccess, onError })
    else ret.mutate(vars, { onSuccess, onError })
  }

  async function add(text: string) {
    if (!month) return false
    try {
      await comment.mutateAsync({ employeeId: Number(month.employeeId), month: month.month, data: { comment: text } })
      await changed()
      return true
    } catch (error) {
      showError(error)
      return false
    }
  }

  return { decide, add, busy: approve.isPending || ret.isPending || comment.isPending }
}
