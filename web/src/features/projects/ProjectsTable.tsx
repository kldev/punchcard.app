import { TriangleAlertIcon } from 'lucide-react'
import type { ListProjectsResponse } from '@/api/models'
import { EmptyRow, NumCell, NumHead, SelectableRow } from '@/components/common/table-parts'
import { ProjectStatusBadge } from '@/components/hours/ProjectStatusBadge'
import { UsedBar } from '@/components/hours/UsedBar'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { hours, shortDay } from '@/lib/format'

const initials = (name: string) =>
  name
    .split(' ')
    .map((w) => w[0])
    .join('')
    .slice(0, 2)
    .toUpperCase()

/** Projects with their dates, who is on them today, hours so far and the used part of the plan. */
export function ProjectsTable({ rows, people, onOpen }: { rows: ListProjectsResponse[]; people: Map<string, string[]>; onOpen: (p: ListProjectsResponse) => void }) {
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Project</TableHead>
          <TableHead>Status</TableHead>
          <TableHead>Dates</TableHead>
          <TableHead>People now</TableHead>
          <NumHead>Hours</NumHead>
          <NumHead>Planned</NumHead>
          <TableHead className="w-40">Used</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {rows.length === 0 && <EmptyRow colSpan={7}>No project matches the filter.</EmptyRow>}
        {rows.map((p) => {
          const names = people.get(p.code) ?? []
          const planned = p.plannedHours === null ? null : Number(p.plannedHours)
          return (
            <SelectableRow key={p.code} onSelect={() => onOpen(p)} label={`${p.code} ${p.name}: open`}>
              <TableCell>
                <span className="font-mono text-xs text-muted-foreground">{p.code}</span> <span className="font-medium">{p.name}</span>
              </TableCell>
              <TableCell>
                <ProjectStatusBadge status={p.status} />
              </TableCell>
              <TableCell className="font-mono text-[0.8125rem] whitespace-nowrap">
                {shortDay(p.startsOn)} – {p.endsOn ? shortDay(p.endsOn) : 'open'}
              </TableCell>
              <TableCell>
                {Number(p.peopleNow) > 0 ? (
                  <span className="flex -space-x-1.5" aria-label={names.join(', ') || `${p.peopleNow} people`}>
                    {names.slice(0, 5).map((n) => (
                      <span key={n} title={n} className="grid size-6 place-items-center rounded-full bg-primary font-mono text-[0.5625rem] text-primary-foreground ring-2 ring-card">
                        {initials(n)}
                      </span>
                    ))}
                    {Number(p.peopleNow) > 5 && (
                      <span className="grid h-6 place-items-center rounded-full bg-secondary px-1.5 font-mono text-[0.5625rem] text-muted-foreground ring-2 ring-card">+{Number(p.peopleNow) - 5}</span>
                    )}
                  </span>
                ) : p.status === 'active' ? (
                  <span className="inline-flex items-center gap-1 text-xs font-medium text-deduction">
                    <TriangleAlertIcon className="size-3.5" /> nobody
                  </span>
                ) : (
                  <span className="text-xs text-muted-foreground">nobody</span>
                )}
              </TableCell>
              <NumCell className={Number(p.hours) ? '' : 'text-muted-foreground'}>{hours(p.hours)}</NumCell>
              <NumCell className="text-muted-foreground">{planned ?? '-'}</NumCell>
              <TableCell>
                <UsedBar used={planned ? Number(p.hours) / planned : null} />
              </TableCell>
            </SelectableRow>
          )
        })}
      </TableBody>
    </Table>
  )
}
