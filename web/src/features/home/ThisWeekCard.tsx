import { format, parseISO } from 'date-fns'
import { cn } from 'cn'
import type { GetWeekResponse } from '@/api/models'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { hours, weekDays } from '@/lib/format'

const minutes = (h: number | string) => Math.round(Number(h) * 60)

/**
 * This week at a glance: hours per day as thin bars (value on top, no norm - Punchcard has none) and per project.
 * Empty past weekdays are pointed out: an empty day means "no work", so a forgotten day is worth a look.
 */
export function ThisWeekCard({ week, today }: { week: GetWeekResponse | undefined; today: string }) {
  const days = weekDays(today)
  const totals = days.map((d) => minutes(week?.days.find((x) => x.date === d)?.hours ?? 0))
  const max = Math.max(...totals, 8 * 60)
  const rows = (week?.rows ?? []).filter((r) => Number(r.total) > 0)
  const weekday = (d: string) => [1, 2, 3, 4, 5].includes(parseISO(d).getDay())
  const forgotten = days.filter((d, i) => d < today && weekday(d) && totals[i] === 0)

  return (
    <Card>
      <CardHeader>
        <CardTitle>This week</CardTitle>
        <CardDescription>
          {hours(week?.total ?? 0)} on {rows.length} {rows.length === 1 ? 'project' : 'projects'}
          {forgotten.length > 0 && (
            <span className="text-[#b86c06]">
              {' '}
              · {forgotten.length} empty {forgotten.length === 1 ? 'weekday' : 'weekdays'}
            </span>
          )}
        </CardDescription>
        <CardAction>
          <Button size="sm" variant="outline" render={<a href="/week" />}>
            Open
          </Button>
        </CardAction>
      </CardHeader>
      <CardContent className="space-y-5">
        {!week ? (
          <Skeleton className="h-36 w-full" />
        ) : (
          <ol className="grid h-36 grid-cols-7 items-end gap-2" aria-label="Hours per day">
            {days.map((d, i) => (
              <li key={d} className="flex h-full flex-col items-center justify-end gap-1">
                <span className="font-mono text-[0.6875rem] tabular-nums">{totals[i] ? hours(totals[i] / 60) : ''}</span>
                <span
                  className={cn('w-full max-w-9 rounded-t-[4px]', totals[i] ? 'bg-primary' : 'h-px bg-border', d === today && totals[i] && 'bg-signal')}
                  style={totals[i] ? { height: `${(totals[i] / max) * 100}%` } : undefined}
                />
                <span className={cn('text-xs', d === today ? 'font-semibold' : 'text-muted-foreground', forgotten.includes(d) && 'text-[#b86c06]')}>{format(parseISO(d), 'EEE')}</span>
              </li>
            ))}
          </ol>
        )}
        <ul className="divide-y text-sm">
          {rows.map((r) => (
            <li key={r.projectCode} className="flex justify-between py-1.5">
              <span>
                <span className="font-mono text-xs text-muted-foreground">{r.projectCode}</span> {r.projectName}
              </span>
              <span className="font-mono tabular-nums">{hours(r.total)}</span>
            </li>
          ))}
          {week && rows.length === 0 && <li className="py-1.5 text-muted-foreground">Nothing recorded this week yet.</li>}
        </ul>
      </CardContent>
    </Card>
  )
}
