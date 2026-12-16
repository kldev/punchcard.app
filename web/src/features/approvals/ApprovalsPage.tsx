import { useState } from 'react'
import { CheckCheckIcon } from 'lucide-react'
import { toast } from 'sonner'
import { useApproveMonths, useListMonths } from '@/api/endpoints/months/months'
import type { ListMonthsResponse } from '@/api/models'
import { navigate, useLocation } from '@/app/router'
import { PageHeader } from '@/app/PageHeader'
import { useSession } from '@/app/useSession'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { showError } from '@/lib/errors'
import { ApprovalDialog } from './ApprovalDialog'
import { monthId, useApprovalsChanged } from './approvals-data'
import { ApprovalsTable } from './ApprovalsTable'
import { DecidedTab } from './DecidedTab'

/**
 * Approvals (design 11-12): the sent months of the people this person decides about - their own people, and for an owner
 * people without a supervisor. One opens to be approved or returned; several picked are approved at once. Decided
 * (?tab=decided): the months approved or returned, read again; an owner reopens an approved one there.
 */
export function ApprovalsPage() {
  const { me } = useSession()
  const { search } = useLocation()
  const tab = search.get('tab') === 'decided' ? 'decided' : 'waiting'
  const list = useListMonths({ PageSize: 100 })
  const approveAll = useApproveMonths()
  const changed = useApprovalsChanged()
  const [open, setOpen] = useState<ListMonthsResponse | null>(null)
  const [picked, setPicked] = useState(new Set<string>())
  const months = list.data?.content ?? []
  const chosen = months.filter((m) => picked.has(monthId(m)))
  const people = [...new Set(months.map((m) => m.employeeName))]

  function approvePicked() {
    approveAll.mutate(
      { data: { months: chosen.map((m) => ({ employeeId: Number(m.employeeId), month: m.month, rowVersion: m.rowVersion })) } },
      {
        onSuccess: async (result) => {
          await changed()
          setPicked(new Set())
          const n = result.approved.length
          if (result.refused.length === 0) toast.success(`${n === 1 ? '1 month' : `${n} months`} approved.`)
          else
            toast.warning(`${n} approved, ${result.refused.length} not.`, {
              description: result.refused.map((r) => r.problems.map((p) => p.detail).join(' ')).join('\n'),
            })
        },
        onError: showError,
      },
    )
  }

  return (
    <div className="space-y-5">
      <PageHeader
        eyebrow={people.length ? `Team · ${people.join(', ')}` : 'Team'}
        title="Approvals"
        description="A month covers all projects of a person. Approve it, or return it with a comment; after a return you see exactly the cells written since then."
        actions={
          tab === 'waiting' && (
            <Button onClick={approvePicked} disabled={chosen.length === 0 || approveAll.isPending}>
              <CheckCheckIcon /> Approve {chosen.length > 0 ? chosen.length : ''} picked
            </Button>
          )
        }
      />
      <Tabs value={tab} onValueChange={(v) => navigate(v === 'waiting' ? '/approvals' : `/approvals?tab=${v}`, { replace: true })}>
        <TabsList>
          <TabsTrigger value="waiting">Waiting{list.data ? ` · ${months.length}${list.data.hasMore ? '+' : ''}` : ''}</TabsTrigger>
          <TabsTrigger value="decided">Decided</TabsTrigger>
        </TabsList>
        <TabsContent value="waiting" className="space-y-3 pt-4">
          {list.isPending ? (
            <Skeleton className="h-48 w-full rounded-lg" />
          ) : list.isError ? (
            <div role="alert" className="rounded-lg border border-deduction/40 bg-deduction/5 p-4 text-sm">
              {list.error instanceof Error ? list.error.message : 'The months did not load.'}{' '}
              <Button variant="link" className="px-0" onClick={() => void list.refetch()}>
                Try again
              </Button>
            </div>
          ) : (
            <ApprovalsTable months={months} picked={picked} onPick={setPicked} onOpen={setOpen} />
          )}
          {list.data?.hasMore && <p className="text-xs text-muted-foreground">Only the 100 oldest are shown; decide about them to see the rest.</p>}
        </TabsContent>
        <TabsContent value="decided" className="pt-4">
          <DecidedTab onOpen={setOpen} />
        </TabsContent>
      </Tabs>
      <ApprovalDialog month={open} meId={String(me.id)} onClose={() => setOpen(null)} />
    </div>
  )
}
