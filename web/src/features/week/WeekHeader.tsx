import type { ReactNode } from 'react'
import { ChevronLeftIcon, ChevronRightIcon } from 'lucide-react'
import type { GetWeekMonth } from '@/api/models'
import { MonthStatusBadge } from '@/components/hours/MonthStatusBadge'
import { Button } from '@/components/ui/button'
import { monthName, shortDay, weekOf } from '@/lib/format'

/** The week's title (dates, the months it belongs to with their status), moving between weeks, and the actions. */
export function WeekHeader({
  days,
  months,
  today,
  onGo,
  actions,
}: {
  days: string[]
  months: GetWeekMonth[]
  today: string
  onGo: (target: 'previous' | 'this' | 'next') => void
  actions: ReactNode
}) {
  return (
    <div className="flex flex-wrap items-end justify-between gap-4">
      <div className="space-y-2">
        <p className="flex items-center gap-2 font-mono text-[0.6875rem] tracking-[0.18em] text-primary/70 uppercase">
          <span aria-hidden className="h-0.5 w-6 bg-signal" />
          My week · week {weekOf(days[0])}
        </p>
        <h1 className="font-heading text-3xl leading-[1.05] font-semibold tracking-tight sm:text-4xl">
          {shortDay(days[0])} – {shortDay(days[6])} <span className="text-muted-foreground">{days[6].slice(0, 4)}</span>
        </h1>
        <div className="flex flex-wrap items-center gap-2">
          {months.map((m) => (
            <MonthStatusBadge key={m.first} status={m.status} prefix={monthName(m.first)} />
          ))}
          {months.length > 1 && <span className="text-xs text-muted-foreground">this week belongs to two months</span>}
        </div>
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <div className="flex items-center rounded-md border bg-card">
          <Button variant="ghost" size="icon" aria-label="Previous week" onClick={() => onGo('previous')}>
            <ChevronLeftIcon />
          </Button>
          <Button variant="ghost" size="sm" onClick={() => onGo('this')} disabled={days.includes(today)}>
            This week
          </Button>
          <Button variant="ghost" size="icon" aria-label="Next week" onClick={() => onGo('next')}>
            <ChevronRightIcon />
          </Button>
        </div>
        {actions}
      </div>
    </div>
  )
}
