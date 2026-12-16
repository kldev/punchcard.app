import { format, parseISO } from 'date-fns'
import { cn } from 'cn'
import { useWeekHours } from '@/api/endpoints/reports/reports'
import { EmptyRow, NumCell, NumHead } from '@/components/common/table-parts'
import { MonthStatusBadge } from '@/components/hours/MonthStatusBadge'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableFooter, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { hours, weekDays, weekOf } from '@/lib/format'
import { CsvLink, ReportError } from './report-parts'

const long = 12 * 60

/**
 * Who worked how much each day of the week, all projects together: a manager and an owner see everybody, a supervisor
 * their people. Days above 12 hours are marked; a person's projects are in the row's title; the last column is the
 * status of the person's month of the Sunday.
 */
export function WeekReport({ monday }: { monday: string }) {
  const days = weekDays(monday)
  const report = useWeekHours({ From: days[0], To: days[6] })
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
  const sum = (byDay: Map<string, number>) => days.reduce((s, d) => s + (byDay.get(d) ?? 0), 0)
  const dayTotal = (d: string) => rows.reduce((s, [, p]) => s + (p.byDay.get(d) ?? 0), 0)
  const min = (m: number) => hours(m / 60)

  return (
    <div className="space-y-3">
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>Person · week {weekOf(monday)}</TableHead>
            {days.map((d) => (
              <NumHead key={d}>{format(parseISO(d), 'EEE d')}</NumHead>
            ))}
            <NumHead>Week</NumHead>
            <TableHead>Month of {format(parseISO(days[6]), 'MMM')}</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {rows.length === 0 && <EmptyRow colSpan={10}>Nobody you may see recorded hours this week.</EmptyRow>}
          {rows.map(([id, p]) => (
            <TableRow key={id} title={p.projects.join(' · ')}>
              <TableCell className="font-medium">{p.name}</TableCell>
              {days.map((d) => {
                const m = p.byDay.get(d) ?? 0
                return (
                  <NumCell key={d} className={cn(!m && 'text-muted-foreground/50', m > long && 'font-semibold text-[#b86c06]')}>
                    {m ? min(m) : '·'}
                    {m > long && ' !'}
                  </NumCell>
                )
              })}
              <NumCell className="font-medium">{min(sum(p.byDay))}</NumCell>
              <TableCell>
                <MonthStatusBadge status={p.status} />
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
        <TableFooter>
          <TableRow>
            <TableCell>Together</TableCell>
            {days.map((d) => (
              <NumCell key={d}>{dayTotal(d) ? min(dayTotal(d)) : '·'}</NumCell>
            ))}
            <NumCell>{hours(report.data.total.hours)}</NumCell>
            <TableCell />
          </TableRow>
        </TableFooter>
      </Table>
      <div className="flex justify-end">
        <CsvLink path="/api/reports/week" params={{ From: days[0], To: days[6] }} />
      </div>
    </div>
  )
}
