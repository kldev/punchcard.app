import { ArrowRightIcon } from 'lucide-react'
import type { ListMyMonthsResponse } from '@/api/models'
import { MonthStatusBadge } from '@/components/hours/MonthStatusBadge'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { hours, monthName } from '@/lib/format'

/**
 * What happens next to a month. Who decides is named only where it is known: a sent month waits for the current
 * supervisor; an approved or returned one may have been decided by an owner, and the list does not say who.
 */
const next: Record<string, (approver: string) => string> = {
  draft: () => 'Open - send it when the last day is recorded.',
  submitted: (approver) => `Waiting for ${approver}. The days are read-only until a decision.`,
  approved: () => 'Approved. Final - it counts in every report.',
  returned: () => 'Returned with a comment. Change the hours and send it again.',
}

/**
 * Last month and this month of the signed-in person: status, hours and what happens next. A month without hours is a
 * draft. [supervisor]: who approves the months now (person.supervisorName of GET /api/auth/me); null: an owner does.
 */
export function MonthsCard({ months, list, supervisor }: { months: string[]; list: ListMyMonthsResponse[] | undefined; supervisor: string | null }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>My months</CardTitle>
        <CardDescription>A month covers all your projects; {supervisor ? `your supervisor, ${supervisor},` : 'an owner'} approves it as a whole.</CardDescription>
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
                      <p className="text-sm text-muted-foreground">{next[status]?.(supervisor ?? 'an owner') ?? ''}</p>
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
