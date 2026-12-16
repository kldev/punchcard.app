import { toast } from 'sonner'
import { useChangeAssignmentDates, useDeleteAssignment, useListAssignments } from '@/api/endpoints/assignments/assignments'
import type { ListAssignmentsResponse, ListProjectsResponse } from '@/api/models'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { useToday } from '@/hooks/use-today'
import { showError } from '@/lib/errors'
import { shortDay } from '@/lib/format'
import { AssignForm } from './AssignForm'
import { useProjectsChanged } from './projects-data'

/**
 * Who may record hours on the project and when. One that already started ends today (its hours stay); one that has not
 * started yet has no hours and is deleted. The API keeps the rules: within the project and the employment, no overlap,
 * not shortened past a day with hours (51024-51027).
 */
export function AssignmentsEditor({ project }: { project: ListProjectsResponse }) {
  const today = useToday()
  const list = useListAssignments({ Project: project.code, PageSize: 100 })
  const end = useChangeAssignmentDates()
  const remove = useDeleteAssignment()
  const changed = useProjectsChanged()
  const closed = project.status === 'closed'
  const rows = list.data?.content ?? []

  function act(a: ListAssignmentsResponse) {
    const onError = showError
    const onSuccess = async () => {
      await changed()
      toast.success(a.from > today ? `${a.employeeName}'s assignment deleted.` : `${a.employeeName}'s assignment ends today.`)
    }
    if (a.from > today) remove.mutate({ id: Number(a.id) }, { onSuccess, onError })
    else end.mutate({ id: Number(a.id), data: { from: a.from, to: today } }, { onSuccess, onError })
  }

  return (
    <section className="space-y-3">
      <h3 className="font-mono text-[0.6875rem] tracking-[0.08em] text-primary/70 uppercase">Assignments</h3>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>Person</TableHead>
            <TableHead>From – to</TableHead>
            <TableHead />
          </TableRow>
        </TableHeader>
        <TableBody>
          {rows.length === 0 && (
            <TableRow>
              <TableCell colSpan={3} className="py-6 text-center text-sm text-muted-foreground">
                {list.isPending ? 'Reading…' : 'Nobody is assigned. That is a normal state for a project, not a mistake.'}
              </TableCell>
            </TableRow>
          )}
          {rows.map((a) => {
            const ended = a.to !== null && a.to < today
            return (
              <TableRow key={String(a.id)} className={ended ? 'text-muted-foreground' : ''}>
                <TableCell className="font-medium">{a.employeeName}</TableCell>
                <TableCell className="font-mono text-[0.8125rem] whitespace-nowrap">
                  {shortDay(a.from)} – {a.to ? shortDay(a.to) : 'open'}
                  {ended && <span className="ml-1.5 font-sans text-xs">ended</span>}
                  {a.from > today && <span className="ml-1.5 font-sans text-xs text-[#b86c06]">starts later</span>}
                </TableCell>
                <TableCell className="text-right">
                  {!ended && !closed && a.to !== today && (
                    <Button type="button" size="sm" variant="ghost" disabled={end.isPending || remove.isPending} onClick={() => act(a)}>
                      {a.from > today ? 'Delete' : 'End today'}
                    </Button>
                  )}
                </TableCell>
              </TableRow>
            )
          })}
        </TableBody>
      </Table>
      {!closed && <AssignForm project={project} />}
      <p className="text-xs text-muted-foreground">
        An assignment fits within the project and the employment; two of one person on one project never overlap. It cannot be shortened past days that already have hours.
      </p>
    </section>
  )
}
