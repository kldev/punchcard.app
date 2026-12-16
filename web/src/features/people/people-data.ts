import { useQueryClient } from '@tanstack/react-query'
import { useListAccounts } from '@/api/endpoints/accounts/accounts'
import { useListEmployees } from '@/api/endpoints/employees/employees'
import type { ListAccountsResponse, ListEmployeesResponse } from '@/api/models'

export const roles = ['employee', 'manager', 'owner'] as const
export type Role = (typeof roles)[number]

export const roleLabel: Record<Role, string> = { employee: 'Employee', manager: 'Manager', owner: 'Owner' }

/** A person of the company with their account, if they have one. */
export interface Person {
  employee: ListEmployeesResponse
  account: ListAccountsResponse | undefined
}

/** The whole list is one slice of 100: the company is small; HasMore says when it is not. */
const all = { PageSize: 100 }

/**
 * Employees (GET /api/employees) and accounts (GET /api/accounts) joined by the account's employee. The system account
 * has no employee and is not shown.
 */
export function usePeople() {
  const employees = useListEmployees(all)
  const accounts = useListAccounts(all)
  const byEmployee = new Map((accounts.data?.content ?? []).filter((a) => a.employeeId !== null).map((a) => [String(a.employeeId), a]))
  const people: Person[] = (employees.data?.content ?? []).map((e) => ({ employee: e, account: byEmployee.get(String(e.id)) }))
  const owners = (accounts.data?.content ?? []).filter((a) => a.status === 'active' && a.roles.includes('owner')).length
  return {
    people,
    owners,
    isPending: employees.isPending || accounts.isPending,
    error: employees.error ?? accounts.error,
    hasMore: Boolean(employees.data?.hasMore || accounts.data?.hasMore),
    retry: () => void Promise.all([employees.refetch(), accounts.refetch()]),
  }
}

/** After a change: employees, accounts and sign-ins read again. */
export function usePeopleChanged() {
  const client = useQueryClient()
  return () => client.invalidateQueries({ predicate: (q) => /^\/api\/(employees|accounts)/.test(String(q.queryKey[0])) })
}

/** The account is locked after wrong passwords now (lockedUntil is UTC without a zone). */
export const lockedNow = (account: ListAccountsResponse | undefined, now: number) =>
  Boolean(account?.lockedUntil && Date.parse(`${account.lockedUntil}Z`) > now)

/**
 * A temporary password the owner passes on in person: four groups of four letters and digits, with at least one of
 * each (PasswordRules: letters and a digit). Never stored on the page.
 */
export function temporaryPassword() {
  const letters = 'abcdefghjkmnpqrstuvwxyz'
  const digits = '23456789'
  const pick = (set: string, n: number) => Array.from(crypto.getRandomValues(new Uint32Array(n)), (v) => set[v % set.length]).join('')
  return `${pick(letters, 4)}-${pick(letters + digits, 4)}-${pick(letters, 4)}-${pick(digits, 4)}`
}
