import type { ListMonthsResponse } from '@/api/models'
import { monthId } from './approvals-data'
import { EmptyRow, NumCell, NumHead, SelectableRow } from '@/components/common/table-parts'
import { MonthStatusBadge } from '@/components/hours/MonthStatusBadge'
import { Checkbox } from '@/components/ui/checkbox'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { hours, monthName, shortDay } from '@/lib/format'

/** The sent months waiting for this person's decision, oldest first; a row opens the month, a box picks it for Approve. */
export function ApprovalsTable({
  months,
  picked,
  onPick,
  onOpen,
}: {
  months: ListMonthsResponse[]
  picked: Set<string>
  onPick: (picked: Set<string>) => void
  onOpen: (m: ListMonthsResponse) => void
}) {
  const all = months.length > 0 && months.every((m) => picked.has(monthId(m)))
  const toggle = (id: string, on: boolean) => {
    const next = new Set(picked)
    if (on) next.add(id)
    else next.delete(id)
    onPick(next)
  }
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead className="w-10">
            <Checkbox aria-label="Pick all" checked={all} onCheckedChange={(on) => onPick(new Set(on ? months.map(monthId) : []))} disabled={months.length === 0} />
          </TableHead>
          <TableHead>Person</TableHead>
          <TableHead>Month</TableHead>
          <TableHead>Sent</TableHead>
          <NumHead>Hours</NumHead>
          <NumHead>Days over 12 h</NumHead>
          <TableHead>Status</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {months.length === 0 && <EmptyRow colSpan={7}>Nobody sent a month to you. Nothing waits.</EmptyRow>}
        {months.map((m) => (
          <SelectableRow key={monthId(m)} selected={picked.has(monthId(m))} onSelect={() => onOpen(m)} label={`${m.employeeName} ${monthName(m.month)}: open`}>
            <TableCell onClick={(e) => e.stopPropagation()}>
              <Checkbox aria-label={`Pick ${m.employeeName} ${monthName(m.month)}`} checked={picked.has(monthId(m))} onCheckedChange={(on) => toggle(monthId(m), on)} />
            </TableCell>
            <TableCell className="font-medium">{m.employeeName}</TableCell>
            <TableCell>{monthName(m.month)}</TableCell>
            <TableCell className="text-sm text-muted-foreground">{shortDay(m.statusChangedAt.slice(0, 10))}</TableCell>
            <NumCell>{hours(m.hours)}</NumCell>
            <NumCell className={Number(m.longDays) ? 'text-[#b86c06]' : 'text-muted-foreground'}>{Number(m.longDays) || '-'}</NumCell>
            <TableCell>
              <MonthStatusBadge status={m.status} />
            </TableCell>
          </SelectableRow>
        ))}
      </TableBody>
    </Table>
  )
}
