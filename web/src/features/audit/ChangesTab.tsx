import { useState } from 'react'
import { cn } from 'cn'
import { getListAuditChangesQueryKey, listAuditChanges } from '@/api/endpoints/audit/audit'
import type { ListAuditChangesParams, ListAuditChangesResponse } from '@/api/models'
import { EmptyRow } from '@/components/common/table-parts'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { FilterSelect } from '@/components/common/FilterSelect'
import { AuditFilters, useAccountChoices } from './AuditFilters'
import { useSlices } from '@/hooks/use-slices'
import { auditPageSize, auditTables, tableLabel, when, type Period } from './audit-data'

const actionTone: Record<string, string> = {
  insert: 'bg-leave text-leave-foreground',
  update: 'bg-shift-2 text-shift-2-foreground',
  delete: 'bg-deduction/12 text-deduction',
}

/** What a change did, in words: the columns of an update (the view compares the rows), or the whole row. */
function changeOf(c: ListAuditChangesResponse) {
  if (c.action === 'insert') return 'new row'
  if (c.action === 'delete') return 'row deleted'
  return c.changedFields ? c.changedFields.replaceAll('_', ' ') : 'nothing but the bookkeeping'
}

/**
 * Every change of an audited table (GET /api/audit/changes), the newest first: who made it, the owner who acted as them,
 * the action and what changed. Filtered by table, person and period in the API.
 */
export function ChangesTab() {
  const accounts = useAccountChoices()
  const [table, setTable] = useState('')
  const [by, setBy] = useState('')
  const [period, setPeriod] = useState<Period>({ from: '', to: '' })
  const params: ListAuditChangesParams = {
    Table: table || undefined,
    ChangedBy: by || undefined,
    From: period.from || undefined,
    To: period.to || undefined,
    PageSize: auditPageSize,
  }
  const list = useSlices(getListAuditChangesQueryKey(params), (page, signal) => listAuditChanges({ ...params, Page: page }, { signal }))

  return (
    <div className="space-y-4">
      <AuditFilters prefix="changes" period={period} onPeriod={setPeriod}>
        <FilterSelect id="changes-table" label="What" allLabel="Every table" items={auditTables} value={table} onChange={setTable} />
        <FilterSelect id="changes-by" label="Who" allLabel="Everybody" items={accounts} value={by} onChange={setBy} />
      </AuditFilters>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>When</TableHead>
            <TableHead>Who</TableHead>
            <TableHead>What</TableHead>
            <TableHead>Change</TableHead>
            <TableHead>Table</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {list.rows.map((c) => (
            <TableRow key={String(c.id)}>
              <TableCell className="font-mono text-[0.8125rem] whitespace-nowrap">{when(c.changedAt)}</TableCell>
              <TableCell className="text-sm">
                <span className="font-medium">{c.changedByName ?? c.changedByUsername ?? 'nobody'}</span>
                {c.actedBy != null && (
                  <span className="block text-xs text-muted-foreground">by {c.actedByName ?? c.actedByUsername}, acting as them</span>
                )}
              </TableCell>
              <TableCell>
                <span className={cn('rounded-full px-2 py-0.5 text-xs font-medium', actionTone[c.action])}>{c.action}</span>
              </TableCell>
              <TableCell className="text-sm whitespace-normal">
                {tableLabel(c.table)} <span className="font-mono text-xs text-muted-foreground">#{c.rowId}</span> · {changeOf(c)}
              </TableCell>
              <TableCell className="font-mono text-xs text-muted-foreground">{c.table}</TableCell>
            </TableRow>
          ))}
          {list.isPending && (
            <TableRow>
              <TableCell colSpan={5}>
                <Skeleton className="h-24 w-full" />
              </TableCell>
            </TableRow>
          )}
          {list.isSuccess && list.rows.length === 0 && <EmptyRow colSpan={5}>No changes match these filters.</EmptyRow>}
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
