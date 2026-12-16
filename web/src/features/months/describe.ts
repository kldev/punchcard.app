import type { GetMyMonthResponse } from '@/api/models'
import { day } from '@/lib/format'

/**
 * One sentence on where the month stands. Who decided comes from the comment written with the decision (same moment
 * as the status change); a decision without a comment leaves no name, then only the day is said.
 */
export function describe(month: GetMyMonthResponse) {
  const at = month.statusChangedAt
  const on = at ? ` on ${day(at.slice(0, 10))}` : ''
  const decision = month.comments.findLast((c) => c.createdAt === at && (c.action === 'approve' || c.action === 'return'))
  const by = decision ? ` by ${decision.authorName}` : ''
  switch (month.status) {
    case 'submitted':
      return `Sent${on} - waiting for a decision. Take it back to change the hours.`
    case 'approved':
      return `Approved${by}${on}. The hours are final; only an owner can reopen the month.`
    case 'returned':
      return `Returned${by}${on} - change the hours and send it again.`
    default:
      return 'Open: hours can be typed and changed. Send it when it is complete.'
  }
}
