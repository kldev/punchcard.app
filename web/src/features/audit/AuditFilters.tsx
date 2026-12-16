import type { ReactNode } from 'react'
import { useListAccounts } from '@/api/endpoints/accounts/accounts'
import { Field } from '@/components/common/Field'
import { DatePicker } from '@/components/DatePicker'
import type { Period } from './audit-data'

/** The accounts as choices of a filter, by username (an owner reads them: manage_accounts). */
export function useAccountChoices() {
  const accounts = useListAccounts({ PageSize: 100, Sort: 'username' })
  return (accounts.data?.content ?? []).map((a) => ({ value: String(a.id), label: a.username }))
}

/** The filters over a list: its own choices, then the period, both days counted (company days, as the API reads them). */
export function AuditFilters({ prefix, period, onPeriod, children }: { prefix: string; period: Period; onPeriod: (p: Period) => void; children: ReactNode }) {
  return (
    <div className="flex flex-wrap items-start gap-3">
      {children}
      <Field label="From" htmlFor={`${prefix}-from`}>
        <DatePicker id={`${prefix}-from`} value={period.from} onChange={(from) => onPeriod({ ...period, from })} placeholder="The beginning" clearLabel="The beginning" />
      </Field>
      <Field label="To" htmlFor={`${prefix}-to`}>
        <DatePicker id={`${prefix}-to`} value={period.to} onChange={(to) => onPeriod({ ...period, to })} placeholder="Today" clearLabel="Today" />
      </Field>
    </div>
  )
}
