import { useListAssignments } from '@/api/endpoints/assignments/assignments'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { useEndAssignment } from '@/features/projects/useEndAssignment'
import { dayOfYear } from '@/lib/format'

/**
 * The projects of one person (GET /api/assignments?employeeId=): the current and coming ones first, then the ended,
 * newest first. Each can end today, or be deleted when it has not started. Who manages assignments sees it
 * (manage_assignments); new ones are made on the project (Projects).
 */
export function PersonAssignments({ employeeId, name }: { employeeId: number; name: string }) {
  const list = useListAssignments({ EmployeeId: employeeId, PageSize: 100 })
  const { today, act, busy, canEnd, label } = useEndAssignment()
  const ended = (to: string | null) => to !== null && to < today
  const rows = [...(list.data?.content ?? [])].sort(
    (a, b) => Number(ended(a.to)) - Number(ended(b.to)) || b.from.localeCompare(a.from),
  )

  return (
    <section className="grid gap-3 border-t pt-5">
      <h3 className="font-mono text-[0.6875rem] tracking-[0.08em] text-primary/70 uppercase">Assignments</h3>
      <Table aria-label="Assignments">
        <TableHeader>
          <TableRow>
            <TableHead>Project</TableHead>
            <TableHead>From – to</TableHead>
            <TableHead />
          </TableRow>
        </TableHeader>
        <TableBody>
          {rows.length === 0 && (
            <TableRow>
              <TableCell colSpan={3} className="py-6 text-center text-sm text-muted-foreground">
                {list.isPending ? 'Reading…' : 'Not on any project. Assignments are made on the project, in Projects.'}
              </TableCell>
            </TableRow>
          )}
          {rows.map((a) => (
            <TableRow key={String(a.id)} className={ended(a.to) ? 'text-muted-foreground' : ''}>
              <TableCell>
                <span className="font-mono text-[0.8125rem]">{a.projectCode}</span> <span className="font-medium">{a.projectName}</span>
                {a.projectStatus !== 'active' && <span className="ml-1.5 text-xs text-muted-foreground">{a.projectStatus.replace('_', ' ')}</span>}
              </TableCell>
              <TableCell className="font-mono text-[0.8125rem] whitespace-nowrap">
                {dayOfYear(a.from, today)} – {a.to ? dayOfYear(a.to, today) : 'open'}
                {ended(a.to) && <span className="ml-1.5 font-sans text-xs">ended</span>}
                {a.from > today && <span className="ml-1.5 font-sans text-xs text-[#b86c06]">starts later</span>}
              </TableCell>
              <TableCell className="text-right">
                {canEnd(a) && (
                  <Button type="button" size="sm" variant="ghost" disabled={busy} aria-label={`${label(a)}: ${a.projectCode}`} onClick={() => act(a, `${name}'s ${a.projectCode}`)}>
                    {label(a)}
                  </Button>
                )}
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </section>
  )
}
