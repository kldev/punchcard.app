import { format, parseISO } from 'date-fns'
import { cn } from 'cn'
import { useWeekHours } from '@/api/endpoints/reports/reports'
import { EmptyRow, NumCell, NumHead } from '@/components/common/table-parts'
import { MonthStatusBadge } from '@/components/hours/MonthStatusBadge'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableFooter, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { hours, monthName, plusDays, weekOf } from '@/lib/format'
import { CsvLink, ReportError } from './report-parts'

const long = 12 * 60

/** One column of the table: a day of a week, or a week (Monday to Sunday, cut to the month) of a month. */
interface Column {
  key: string
  label: string
  days: string[]
}

function daysOf(from: string, to: string) {
  const days: string[] = []
  for (let d = from; d <= to; d = plusDays(d, 1)) days.push(d)
  return days
}

function columnsOf(from: string, to: string, period: 'week' | 'month'): Column[] {
  const days = daysOf(from, to)
  if (period === 'week') return days.map((d) => ({ key: d, label: format(parseISO(d), 'EEE d'), days: [d] }))
  const weeks: Column[] = []
  for (const d of days) {
    if (weeks.length === 0 || parseISO(d).getDay() === 1) weeks.push({ key: d, label: '', days: [] })
    weeks[weeks.length - 1].days.push(d)
  }
  for (const w of weeks) {
    const first = parseISO(w.days[0])
    const last = parseISO(w.days[w.days.length - 1])
    w.label = `${format(first, 'd')}–${format(last, 'd MMM')}`
  }
  return weeks
}

/**
 * Who worked how much, all projects together: a manager and an owner see everybody, a supervisor their people. A week
 * has a column per day (days above 12 hours are marked); a month a column per week. A person's projects are in the
 * row's title; the last column is the status of the person's month of the period's last day.
 */
export function PeopleReport({ from, to, period }: { from: string; to: string; period: 'week' | 'month' }) {
  const columns = columnsOf(from, to, period)
  const report = useWeekHours({ From: from, To: to })
  if (report.isPending) return <Skeleton className="h-72 w-full rounded-xl" />
  if (report.isError) return <ReportError error={report.error} onRetry={() => void report.refetch()} />

  // rows come per person and project: add them up per person, minutes by day
  const people = new Map<string, { name: string; status: string; projects: string[]; byDay: Map<string, number> }>()
  for (const r of report.data.rows) {
    const p = people.get(String(r.employeeId)) ?? {
      name: r.employeeName,
      status: r.monthStatus, // the same in every row of the person
      projects: [] as string[],
      byDay: new Map<string, number>(),
    }
    p.projects.push(`${r.projectCode} ${hours(r.hours.hours)}`)
    for (const d of r.days) p.byDay.set(d.on, (p.byDay.get(d.on) ?? 0) + Math.round(Number(d.hours) * 60))
    people.set(String(r.employeeId), p)
  }
  const rows = [...people.entries()].sort(([, a], [, b]) => a.name.localeCompare(b.name))
  const of = (byDay: Map<string, number>, days: string[]) => days.reduce((s, d) => s + (byDay.get(d) ?? 0), 0)
  const together = (days: string[]) => rows.reduce((s, [, p]) => s + of(p.byDay, days), 0)
  const all = daysOf(from, to)
  const min = (m: number) => hours(m / 60)
  const week = period === 'week'

  return (
    <div className="space-y-3">
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>Person · {week ? `week ${weekOf(from)}` : monthName(from)}</TableHead>
            {columns.map((c) => (
              <NumHead key={c.key}>{c.label}</NumHead>
            ))}
            <NumHead>{week ? 'Week' : 'Month'}</NumHead>
            <TableHead>Month of {format(parseISO(to), 'MMM')}</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {rows.length === 0 && (
            <EmptyRow colSpan={columns.length + 3}>Nobody you may see recorded hours this {period}.</EmptyRow>
          )}
          {rows.map(([id, p]) => (
            <TableRow key={id} title={p.projects.join(' · ')}>
              <TableCell className="font-medium">{p.name}</TableCell>
              {columns.map((c) => {
                const m = of(p.byDay, c.days)
                const marked = week && m > long
                return (
                  <NumCell key={c.key} className={cn(!m && 'text-muted-foreground/50', marked && 'font-semibold text-[#b86c06]')}>
                    {m ? min(m) : '·'}
                    {marked && ' !'}
                  </NumCell>
                )
              })}
              <NumCell className="font-medium">{min(of(p.byDay, all))}</NumCell>
              <TableCell>
                <MonthStatusBadge status={p.status} />
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
        <TableFooter>
          <TableRow>
            <TableCell>Together</TableCell>
            {columns.map((c) => (
              <NumCell key={c.key}>{together(c.days) ? min(together(c.days)) : '·'}</NumCell>
            ))}
            <NumCell>{hours(report.data.total.hours)}</NumCell>
            <TableCell />
          </TableRow>
        </TableFooter>
      </Table>
      <div className="flex justify-end">
        <CsvLink path="/api/reports/week" params={{ From: from, To: to }} />
      </div>
    </div>
  )
}
