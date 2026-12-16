import { useState } from 'react'
import { useAllProjects } from '@/api/endpoints/reports/reports'
import { ChartCard } from '@/components/common/ChartCard'
import { KpiTiles } from '@/components/common/KpiTiles'
import { NumCell, NumHead, SelectableRow } from '@/components/common/table-parts'
import { ProjectStatusBadge } from '@/components/hours/ProjectStatusBadge'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableFooter, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { hours, shortDay } from '@/lib/format'
import { APPROVED, ApprovedBars, NOT_YET } from './ApprovedBars'
import { ProjectHoursDialog } from './ProjectHoursDialog'
import { CsvLink, ReportError } from './report-parts'

/** All projects in a period, also those with zero hours; approved and not yet approved apart (rules 12 and 13). */
export function AllProjectsReport({ from, to }: { from: string; to: string }) {
  const report = useAllProjects({ From: from, To: to })
  const [open, setOpen] = useState<string | null>(null)
  if (report.isPending) return <Skeleton className="h-96 w-full rounded-xl" />
  if (report.isError) return <ReportError error={report.error} onRetry={() => void report.refetch()} />

  const rows = [...report.data.rows].sort((a, b) => Number(b.hours.hours) - Number(a.hours.hours) || a.projectCode.localeCompare(b.projectCode))
  const total = Number(report.data.total.hours)
  const approved = Number(report.data.total.approved)
  const withHours = rows.filter((r) => Number(r.hours.hours) > 0).length

  return (
    <div className="space-y-5">
      <KpiTiles
        items={[
          { label: 'Hours in period', value: hours(total), hint: `${shortDay(from)} – ${shortDay(to)}, all people` },
          { label: 'Approved', value: total ? `${Math.round((approved / total) * 100)}%` : '-', hint: `${hours(approved)} in approved months`, tone: 'good' },
          { label: 'Projects with hours', value: `${withHours} / ${rows.length}`, hint: `${rows.length - withHours} have none - still listed` },
        ]}
      />
      <ChartCard
        title="Hours per project"
        description="Approved hours are final; the rest can still change until the month is approved. In the table, a row opens the project by person and week."
        legend={[
          { label: 'Approved', color: APPROVED },
          { label: 'Not yet approved', color: NOT_YET },
        ]}
        chart={<ApprovedBars rows={rows} />}
        table={
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Project</TableHead>
                <TableHead>Status</TableHead>
                <NumHead>Approved</NumHead>
                <NumHead>Not yet</NumHead>
                <NumHead>Total</NumHead>
                <NumHead>Used</NumHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {rows.map((r) => (
                <SelectableRow key={r.projectCode} onSelect={() => setOpen(r.projectCode)} label={`${r.projectCode} ${r.projectName}: open`} className={Number(r.hours.hours) ? '' : 'text-muted-foreground'}>
                  <TableCell>
                    <span className="font-mono text-xs">{r.projectCode}</span> {r.projectName}
                  </TableCell>
                  <TableCell>
                    <ProjectStatusBadge status={r.status} />
                  </TableCell>
                  <NumCell>{hours(r.hours.approved)}</NumCell>
                  <NumCell>{hours(r.hours.notApproved)}</NumCell>
                  <NumCell className="font-medium">{hours(r.hours.hours)}</NumCell>
                  <NumCell className="text-muted-foreground">{r.usedPercent === null ? '-' : `${r.usedPercent}%`}</NumCell>
                </SelectableRow>
              ))}
            </TableBody>
            <TableFooter>
              <TableRow>
                <TableCell colSpan={2}>Together</TableCell>
                <NumCell>{hours(approved)}</NumCell>
                <NumCell>{hours(report.data.total.notApproved)}</NumCell>
                <NumCell>{hours(total)}</NumCell>
                <TableCell />
              </TableRow>
            </TableFooter>
          </Table>
        }
      />
      <div className="flex justify-end">
        <CsvLink path="/api/reports/projects" params={{ From: from, To: to }} />
      </div>
      <ProjectHoursDialog code={open} from={from} to={to} onClose={() => setOpen(null)} />
    </div>
  )
}
