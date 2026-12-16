import { useState } from 'react'
import { getListMonthsQueryKey, listMonths } from '@/api/endpoints/months/months'
import type { ListMonthsParams, ListMonthsResponse } from '@/api/models'
import { FilterSelect } from '@/components/common/FilterSelect'
import { EmptyRow, NumCell, NumHead, SelectableRow } from '@/components/common/table-parts'
import { MonthStatusBadge } from '@/components/hours/MonthStatusBadge'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { useSlices } from '@/hooks/use-slices'
import { useToday } from '@/hooks/use-today'
import { hours, monthName, shortDay } from '@/lib/format'
import { monthId } from './approvals-data'

const statuses = [
  { value: 'approved', label: 'Approved' },
  { value: 'returned', label: 'Returned' },
]

/** The first days of this month and the eleven before it, newest first: the choices of the month filter. */
function lastMonths(today: string) {
  const [year, month] = today.split('-').map(Number)
  return Array.from({ length: 12 }, (_, i) => {
    const d = new Date(Date.UTC(year, month - 1 - i, 1))
    const iso = d.toISOString().slice(0, 10)
    return { value: iso, label: monthName(iso) }
  })
}

/**
 * The decided months (GET /api/months?status=approved&status=returned): of the people one decides about, and for an
 * owner every approved month but their own, the newest month first, with who decided. A row opens the month to read;
 * an owner reopens an approved one there.
 */
export function DecidedTab({ onOpen }: { onOpen: (m: ListMonthsResponse) => void }) {
  const today = useToday()
  const [status, setStatus] = useState('')
  const [month, setMonth] = useState('')
  const params: ListMonthsParams = {
    Status: status ? [status] : ['approved', 'returned'],
    Month: month || undefined,
    PageSize: 50,
  }
  const list = useSlices(getListMonthsQueryKey(params), (page, signal) => listMonths({ ...params, Page: page }, { signal }))

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-start gap-3">
        <FilterSelect id="decided-status" label="Status" allLabel="Approved and returned" items={statuses} value={status} onChange={setStatus} />
        <FilterSelect id="decided-month" label="Month" allLabel="Every month" items={lastMonths(today)} value={month} onChange={setMonth} />
      </div>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>Person</TableHead>
            <TableHead>Month</TableHead>
            <TableHead>Status</TableHead>
            <NumHead>Hours</NumHead>
            <TableHead>Decided by</TableHead>
            <TableHead>On</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {list.rows.map((m) => (
            <SelectableRow key={monthId(m)} onSelect={() => onOpen(m)} label={`${m.employeeName} ${monthName(m.month)}: open`}>
              <TableCell className="font-medium">{m.employeeName}</TableCell>
              <TableCell>{monthName(m.month)}</TableCell>
              <TableCell>
                <MonthStatusBadge status={m.status} />
              </TableCell>
              <NumCell>{hours(m.hours)}</NumCell>
              <TableCell className="text-sm">{m.statusChangedByName ?? <span className="text-muted-foreground">-</span>}</TableCell>
              <TableCell className="text-sm text-muted-foreground">{shortDay(m.statusChangedAt.slice(0, 10))}</TableCell>
            </SelectableRow>
          ))}
          {list.isPending && (
            <TableRow>
              <TableCell colSpan={6}>
                <Skeleton className="h-24 w-full" />
              </TableCell>
            </TableRow>
          )}
          {list.isSuccess && list.rows.length === 0 && <EmptyRow colSpan={6}>No decided months match these filters.</EmptyRow>}
        </TableBody>
      </Table>
      {list.hasNextPage && (
        <Button variant="outline" onClick={() => void list.fetchNextPage()} disabled={list.isFetchingNextPage}>
          Load more
        </Button>
      )}
    </div>
  )
}
