import { useListMonths, useListMyMonths } from '@/api/endpoints/months/months'
import { sections, type SectionId } from './sections'
import type { Session } from './useSession'

/**
 * Pages of 100: the same query as Approvals and Today (GET /api/months?pageSize=100), so the Approvals counter costs no
 * request of its own there; My months reads its own returned months (status=returned). More than 99 reads "99+": with
 * hasMore one page is not the whole.
 */
const page = 100

const shown = (slice: { content: unknown[]; hasMore: boolean } | undefined) =>
  !slice?.content.length ? null : slice.hasMore || slice.content.length > 99 ? '99+' : String(slice.content.length)

/**
 * The counters of the menu (the design's "things waiting for this person"), nothing when zero: by Approvals the months
 * waiting for the person's decision, by My months their own months returned to be changed. A list is read only when its
 * section is in the menu. The actions on months invalidate these queries, so the counters follow them.
 */
export function useCounters(session: Session): Partial<Record<SectionId, string | null>> {
  const visible = (id: SectionId) => sections.some((s) => s.id === id && s.visible(session))
  const waiting = useListMonths({ PageSize: page }, { query: { enabled: visible('approvals') } })
  const returned = useListMyMonths({ Status: ['returned'], PageSize: page }, { query: { enabled: visible('months') } })
  return {
    approvals: visible('approvals') ? shown(waiting.data) : null,
    months: visible('months') ? shown(returned.data) : null,
  }
}
