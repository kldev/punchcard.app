import { useState } from 'react'
import { cn } from 'cn'
import { getListAuditSignInsQueryKey, listAuditSignIns } from '@/api/endpoints/audit/audit'
import type { ListAuditSignInsParams } from '@/api/models'
import { EmptyRow } from '@/components/common/table-parts'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { FilterSelect } from '@/components/common/FilterSelect'
import { AuditFilters, useAccountChoices } from './AuditFilters'
import { useSlices } from '@/hooks/use-slices'
import { auditPageSize, resultLabel, signInResults, when, type Period } from './audit-data'

/**
 * Every sign-in attempt (GET /api/audit/sign-ins), the newest first: an unknown username has no account and no text -
 * the log never keeps what was typed, people type passwords into that field. Signing out is not an attempt: it is in
 * the sessions of an account.
 */
export function SignInsTab() {
  const accounts = useAccountChoices()
  const [result, setResult] = useState('')
  const [account, setAccount] = useState('')
  const [period, setPeriod] = useState<Period>({ from: '', to: '' })
  const params: ListAuditSignInsParams = {
    Result: result ? [result] : undefined,
    AccountId: account || undefined,
    From: period.from || undefined,
    To: period.to || undefined,
    PageSize: auditPageSize,
  }
  const list = useSlices(getListAuditSignInsQueryKey(params), (page, signal) => listAuditSignIns({ ...params, Page: page }, { signal }))

  return (
    <div className="space-y-4">
      <AuditFilters prefix="signins" period={period} onPeriod={setPeriod}>
        <FilterSelect id="signins-result" label="Result" allLabel="Every result" items={signInResults} value={result} onChange={setResult} />
        <FilterSelect id="signins-account" label="Account" allLabel="Every account" items={accounts} value={account} onChange={setAccount} />
      </AuditFilters>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>When</TableHead>
            <TableHead>Username</TableHead>
            <TableHead>Person</TableHead>
            <TableHead>Result</TableHead>
            <TableHead>From</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {list.rows.map((s) => {
            const bad = s.result !== 'signed_in'
            return (
              <TableRow key={String(s.id)}>
                <TableCell className="font-mono text-[0.8125rem] whitespace-nowrap">{when(s.attemptedAt)}</TableCell>
                <TableCell className="font-mono text-[0.8125rem]">{s.username ?? <span className="text-muted-foreground">-</span>}</TableCell>
                <TableCell className="text-sm">{s.employeeName ?? <span className="text-muted-foreground">{s.accountId == null ? 'unknown user' : 'no employee'}</span>}</TableCell>
                <TableCell>
                  <span className={cn('rounded-full px-2 py-0.5 text-xs font-medium', bad ? 'bg-deduction/12 text-deduction' : 'bg-secondary ring-1 ring-border')}>
                    {resultLabel(s.result)}
                  </span>
                </TableCell>
                <TableCell className="font-mono text-xs text-muted-foreground" title={s.userAgent ?? undefined}>
                  {s.ipAddress ?? '-'}
                </TableCell>
              </TableRow>
            )
          })}
          {list.isPending && (
            <TableRow>
              <TableCell colSpan={5}>
                <Skeleton className="h-24 w-full" />
              </TableCell>
            </TableRow>
          )}
          {list.isSuccess && list.rows.length === 0 && <EmptyRow colSpan={5}>No sign-in attempts match these filters.</EmptyRow>}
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
