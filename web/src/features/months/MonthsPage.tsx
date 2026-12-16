import { useListMyMonths } from '@/api/endpoints/months/months'
import { PageHeader } from '@/app/PageHeader'
import { navigate, useLocation } from '@/app/router'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { MonthDetail } from './MonthDetail'
import { monthParam } from './months-data'
import { MyMonthsTable } from './MyMonthsTable'

/**
 * My months (design 09): the list of one's own months (GET /api/my/months) and the chosen one beside it. The chosen
 * month is in the address (/months?month=2026-10), so a link and Back keep it; none chosen → the newest.
 */
export function MonthsPage() {
  const { search } = useLocation()
  const list = useListMyMonths({ PageSize: 100 })
  const months = list.data?.content ?? []
  const wanted = search.get('month')
  const selected = months.find((m) => monthParam(m.month) === wanted)?.month ?? months[0]?.month

  return (
    <div className="space-y-5">
      <PageHeader
        eyebrow="My work"
        title="My months"
        description="A month covers all your projects. Send it when it is complete; your supervisor approves it or returns it with a comment."
      />
      <div className="grid items-start gap-5 lg:grid-cols-[minmax(0,24rem)_1fr]">
        {list.isPending ? (
          <Skeleton className="h-48 w-full rounded-xl" />
        ) : list.isError ? (
          <Card>
            <CardContent className="py-6 text-sm text-destructive">
              {list.error instanceof Error ? list.error.message : 'The months did not load.'}{' '}
              <Button variant="link" className="px-0" onClick={() => void list.refetch()}>
                Try again
              </Button>
            </CardContent>
          </Card>
        ) : (
          <MyMonthsTable months={months} selected={selected} onSelect={(m) => navigate(`/months?month=${monthParam(m)}`, { replace: true })} />
        )}
        {selected && <MonthDetail key={selected} month={selected} />}
      </div>
    </div>
  )
}
