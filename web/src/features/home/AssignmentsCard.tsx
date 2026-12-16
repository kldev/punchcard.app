import { differenceInCalendarDays, parseISO } from 'date-fns'
import { useMyAssignments } from '@/api/endpoints/assignments/assignments'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { shortDay } from '@/lib/format'

const days = (from: string, to: string) => differenceInCalendarDays(parseISO(to), parseISO(from))

/** Projects the person can record hours on, with how long the assignment still runs; ones ended in the last two weeks greyed. */
export function AssignmentsCard({ today }: { today: string }) {
  const list = useMyAssignments(undefined)
  const own = (list.data ?? [])
    .filter((a) => a.to === null || days(a.to, today) <= 14)
    .sort((a, b) => Number(a.to !== null && a.to < today) - Number(b.to !== null && b.to < today) || a.from.localeCompare(b.from))

  return (
    <Card>
      <CardHeader>
        <CardTitle>My projects</CardTitle>
        <CardDescription>Only these rows appear in your week. Assignments are planned by a manager.</CardDescription>
      </CardHeader>
      <CardContent>
        {list.isPending ? (
          <Skeleton className="h-28 w-full" />
        ) : (
          <ul className="space-y-3">
            {own.map((a) => {
              const ended = a.to !== null && a.to < today
              const notYet = a.from > today
              const left = a.to ? days(today, a.to) : null
              const share = a.to && !notYet ? Math.min(1, days(a.from, today) / Math.max(1, days(a.from, a.to))) : null
              return (
                <li key={String(a.id)} className={ended ? 'opacity-55' : ''}>
                  <div className="flex items-baseline justify-between gap-3 text-sm">
                    <span>
                      <span className="font-mono text-xs text-muted-foreground">{a.projectCode}</span> <span className="font-medium">{a.projectName}</span>
                    </span>
                    <span className="text-xs whitespace-nowrap text-muted-foreground">
                      {ended ? `ended ${shortDay(a.to ?? today)}` : notYet ? `starts ${shortDay(a.from)}` : left === null ? 'open end' : left === 0 ? 'last day today' : `${left} days left`}
                    </span>
                  </div>
                  {share !== null && (
                    <div className="mt-1.5 h-1 overflow-hidden rounded-full bg-secondary">
                      <div className={ended ? 'h-full bg-muted-foreground/50' : 'h-full bg-primary'} style={{ width: `${Math.max(0, share) * 100}%` }} />
                    </div>
                  )}
                  <p className="mt-1 font-mono text-[0.6875rem] text-muted-foreground">
                    {shortDay(a.from)} – {a.to ? shortDay(a.to) : 'open'}
                  </p>
                </li>
              )
            })}
            {own.length === 0 && <li className="text-sm text-muted-foreground">No current assignment - ask your manager.</li>}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}
