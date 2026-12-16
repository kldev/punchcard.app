import { useProjectHours } from '@/api/endpoints/reports/reports'
import { NumCell, NumHead } from '@/components/common/table-parts'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableFooter, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { hours, shortDay } from '@/lib/format'
import { CsvLink, ReportError } from './report-parts'

/** One project of the period: people by week, each total with how much is approved. */
export function ProjectHoursDialog({ code, from, to, onClose }: { code: string | null; from: string; to: string; onClose: () => void }) {
  return (
    <Dialog open={code !== null} onOpenChange={(o) => !o && onClose()}>
      <DialogContent className="max-h-[94vh] overflow-y-auto sm:max-w-4xl">{code && <ProjectHours code={code} from={from} to={to} />}</DialogContent>
    </Dialog>
  )
}

function ProjectHours({ code, from, to }: { code: string; from: string; to: string }) {
  const report = useProjectHours(code, { From: from, To: to })
  if (report.isPending) return <Skeleton className="h-48 w-full rounded-lg" />
  if (report.isError) return <ReportError error={report.error} onRetry={() => void report.refetch()} />
  const r = report.data
  const cell = (employeeId: string | number, week: string) => r.rows.find((x) => String(x.employeeId) === String(employeeId) && x.week === week)

  return (
    <>
      <DialogHeader>
        <DialogTitle>
          {r.projectCode} {r.projectName}
        </DialogTitle>
        <DialogDescription>
          {shortDay(from)} – {shortDay(to)}: {hours(r.total.hours)}, of which {hours(r.total.approved)} approved
          {r.plannedHours !== null && ` · planned ${Number(r.plannedHours)} h, ${r.usedPercent}% used in all`}.
        </DialogDescription>
      </DialogHeader>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>Person</TableHead>
            {r.weeks.map((w) => (
              <NumHead key={w.monday}>week of {shortDay(w.monday)}</NumHead>
            ))}
            <NumHead>Total</NumHead>
            <NumHead>Approved</NumHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {r.people.length === 0 && (
            <TableRow>
              <TableCell colSpan={r.weeks.length + 3} className="py-6 text-center text-sm text-muted-foreground">
                Nobody recorded hours on it in this period.
              </TableCell>
            </TableRow>
          )}
          {r.people.map((p) => (
            <TableRow key={String(p.employeeId)}>
              <TableCell className="font-medium">{p.employeeName}</TableCell>
              {r.weeks.map((w) => (
                <NumCell key={w.monday}>{cell(p.employeeId, w.monday) ? hours(cell(p.employeeId, w.monday)?.hours.hours ?? 0) : '·'}</NumCell>
              ))}
              <NumCell className="font-medium">{hours(p.hours.hours)}</NumCell>
              <NumCell className="text-muted-foreground">{hours(p.hours.approved)}</NumCell>
            </TableRow>
          ))}
        </TableBody>
        <TableFooter>
          <TableRow>
            <TableCell>Together</TableCell>
            {r.weeks.map((w) => (
              <NumCell key={w.monday}>{hours(w.hours.hours)}</NumCell>
            ))}
            <NumCell>{hours(r.total.hours)}</NumCell>
            <NumCell>{hours(r.total.approved)}</NumCell>
          </TableRow>
        </TableFooter>
      </Table>
      <div className="flex justify-end">
        <CsvLink path={`/api/reports/projects/${encodeURIComponent(code)}`} params={{ From: from, To: to }} />
      </div>
    </>
  )
}
