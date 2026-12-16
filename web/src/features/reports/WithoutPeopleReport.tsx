import { useProjectsWithoutPeople } from '@/api/endpoints/reports/reports'
import { EmptyRow } from '@/components/common/table-parts'
import { ProjectStatusBadge } from '@/components/hours/ProjectStatusBadge'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { day, shortDay } from '@/lib/format'
import { CsvLink, ReportError } from './report-parts'

/** Active and planned projects nobody is assigned to on any day of the period: since when, and the last person. */
export function WithoutPeopleReport({ from, to }: { from: string; to: string }) {
  const report = useProjectsWithoutPeople({ From: from, To: to })
  if (report.isPending) return <Skeleton className="h-48 w-full rounded-xl" />
  if (report.isError) return <ReportError error={report.error} onRetry={() => void report.refetch()} />
  const rows = report.data.rows

  return (
    <div className="space-y-3">
      <p className="text-sm text-muted-foreground">
        {shortDay(from)} – {shortDay(to)}. Nobody assigned is a normal state - this list is for planning, not an error report.
      </p>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>Project</TableHead>
            <TableHead>Status</TableHead>
            <TableHead>Nobody since</TableHead>
            <TableHead>Last person</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {rows.length === 0 && <EmptyRow colSpan={4}>Every active or planned project has somebody in this period.</EmptyRow>}
          {rows.map((p) => (
            <TableRow key={p.projectCode}>
              <TableCell>
                <span className="font-mono text-xs text-muted-foreground">{p.projectCode}</span> <span className="font-medium">{p.projectName}</span>
              </TableCell>
              <TableCell>
                <ProjectStatusBadge status={p.status} />
              </TableCell>
              <TableCell className="font-mono text-[0.8125rem]">{day(p.withoutPeopleSince)}</TableCell>
              <TableCell className="text-sm">{p.lastEmployeeName ?? <span className="text-muted-foreground">never anybody</span>}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
      <div className="flex justify-end">
        <CsvLink path="/api/reports/projects-without-people" params={{ From: from, To: to }} />
      </div>
    </div>
  )
}
