import { ArrowRightIcon } from 'lucide-react'
import type { ListMyMonthsResponse } from '@/api/models'
import { MonthStatusBadge } from '@/components/hours/MonthStatusBadge'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { hours, monthName } from '@/lib/format'

const next: Record<string, string> = {
  draft: 'Open - send it when the last day is recorded.',
  submitted: 'Sent - waiting for a decision. The days are read-only until then.',
  approved: 'Approved. Final - it counts in every report.',
  returned: 'Returned with a comment. Change the hours and send it again.',
}

/** Last month and this month of the signed-in person: status, hours and what happens next. A month without hours is a draft. */
export function MonthsCard({ months, list }: { months: string[]; list: ListMyMonthsResponse[] | undefined }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>My months</CardTitle>
        <CardDescription>A month covers all your projects; your supervisor approves it as a whole.</CardDescription>
      </CardHeader>
      <CardContent>
        {!list ? (
          <Skeleton className="h-28 w-full" />
        ) : (
          <ul className="divide-y">
            {months.map((m) => {
              const row = list.find((x) => x.month === m)
              const status = row?.status ?? 'draft'
              return (
                <li key={m}>
                  <a href="/months" className="group flex items-center gap-3 py-3 outline-none focus-visible:bg-accent">
                    <div className="flex-1 space-y-0.5">
                      <p className="flex items-center gap-2 font-medium">
                        {monthName(m)} <MonthStatusBadge status={status} />
                      </p>
                      <p className="text-sm text-muted-foreground">{next[status] ?? ''}</p>
                    </div>
                    <span className="font-mono text-sm tabular-nums">{hours(row?.hours ?? 0)}</span>
                    <ArrowRightIcon className="size-4 text-muted-foreground transition-transform group-hover:translate-x-0.5" />
                  </a>
                </li>
              )
            })}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}
