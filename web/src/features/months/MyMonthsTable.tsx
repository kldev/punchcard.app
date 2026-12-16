import type { ListMyMonthsResponse } from '@/api/models'
import { EmptyRow, NumCell, NumHead, SelectableRow } from '@/components/common/table-parts'
import { MonthStatusBadge } from '@/components/hours/MonthStatusBadge'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { hours, monthName } from '@/lib/format'

/** One's own months, newest first; a row opens the month beside it. */
export function MyMonthsTable({
  months,
  selected,
  onSelect,
}: {
  months: ListMyMonthsResponse[]
  selected: string | undefined
  onSelect: (month: string) => void
}) {
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Month</TableHead>
          <NumHead>Hours</NumHead>
          <TableHead>Status</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {months.length === 0 && <EmptyRow colSpan={3}>No months yet: a month starts with its first hours in My week.</EmptyRow>}
        {months.map((m) => (
          <SelectableRow key={m.month} selected={m.month === selected} onSelect={() => onSelect(m.month)} label={`${monthName(m.month)}: open`}>
            <TableCell className="font-medium">{monthName(m.month)}</TableCell>
            <NumCell>{hours(m.hours)}</NumCell>
            <TableCell>
              <MonthStatusBadge status={m.status} />
            </TableCell>
          </SelectableRow>
        ))}
      </TableBody>
    </Table>
  )
}
