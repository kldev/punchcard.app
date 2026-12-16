import { getISOWeek, parseISO } from 'date-fns'
import { useMyHours } from '@/api/endpoints/reports/reports'
import type { MyHoursRow } from '@/api/models'
import { NumCell, NumHead } from '@/components/common/table-parts'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableFooter, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { hours } from '@/lib/format'
import { periodOf } from './months-data'

const sum = (rows: MyHoursRow[]) => rows.reduce((s, r) => s + Number(r.hours.hours), 0)

/** One's own hours in a month (GET /api/reports/my-hours): a row per project, a column per week the month touches. */
export function MonthByWeek({ month }: { month: string }) {
  const report = useMyHours(periodOf(month))
  if (report.isPending) return <Skeleton className="h-28 w-full" />
  if (report.isError) return <p className="text-sm text-destructive">{report.error instanceof Error ? report.error.message : 'The hours did not load.'}</p>

  const rows = report.data.rows
  const weeks = [...new Set(rows.map((r) => r.week))].sort()
  const codes = [...new Map(rows.map((r) => [r.projectCode, r.projectName])).entries()]
  const cell = (code: string | null, week: string | null) =>
    hours(sum(rows.filter((r) => (code === null || r.projectCode === code) && (week === null || r.week === week))))

  if (rows.length === 0) return <p className="rounded-md border border-dashed p-6 text-center text-sm text-muted-foreground">No hours in this month yet.</p>
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Project</TableHead>
          {weeks.map((w) => (
            <NumHead key={w}>Week {getISOWeek(parseISO(w))}</NumHead>
          ))}
          <NumHead>Month</NumHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {codes.map(([code, name]) => (
          <TableRow key={code}>
            <TableCell>
              <span className="font-mono text-xs text-muted-foreground">{code}</span> {name}
            </TableCell>
            {weeks.map((w) => (
              <NumCell key={w}>{cell(code, w)}</NumCell>
            ))}
            <NumCell className="font-medium">{cell(code, null)}</NumCell>
          </TableRow>
        ))}
      </TableBody>
      <TableFooter>
        <TableRow>
          <TableCell>Together</TableCell>
          {weeks.map((w) => (
            <NumCell key={w}>{cell(null, w)}</NumCell>
          ))}
          <NumCell>{cell(null, null)}</NumCell>
        </TableRow>
      </TableFooter>
    </Table>
  )
}
