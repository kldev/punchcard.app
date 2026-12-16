import { useQueryClient } from '@tanstack/react-query'
import { getListPeopleQueryKey, listPeople, usePeopleSummary } from '@/api/endpoints/people/people'
import type { ListAccountsResponse, ListEmployeesResponse } from '@/api/models'
import { useSlices } from '@/hooks/use-slices'

export const roles = ['employee', 'manager', 'owner'] as const
export type Role = (typeof roles)[number]

export const roleLabel: Record<Role, string> = { employee: 'Employee', manager: 'Manager', owner: 'Owner' }

/** A person of the company with their account, if they have one (GET /api/people). */
export interface Person {
  employee: ListEmployeesResponse
  account: ListAccountsResponse | null
}

const pageSize = 50

/**
 * People with their accounts (GET /api/people), by name, 50 at a time with "Load more"; [search] (part of the name or
 * the username) is asked of the API, so anybody can be found whatever was loaded. The counts of everybody come from
 * GET /api/people/summary: how many, how many need attention, how many active owners.
 */
export function usePeople(search: string) {
  const params = { Search: search || undefined, PageSize: pageSize }
  const list = useSlices(getListPeopleQueryKey(params), (page, signal) => listPeople({ ...params, Page: page }, { signal }))
  const summary = usePeopleSummary()
  return {
    people: list.rows as Person[],
    summary: summary.data,
    isPending: list.isPending,
    error: list.error ?? summary.error,
    hasMore: Boolean(list.hasNextPage),
    loadMore: () => void list.fetchNextPage(),
    loadingMore: list.isFetchingNextPage,
    retry: () => void Promise.all([list.refetch(), summary.refetch()]),
  }
}

/** After a change: people, employees, accounts and sign-ins read again. */
export function usePeopleChanged() {
  const client = useQueryClient()
  return () => client.invalidateQueries({ predicate: (q) => /^\/api\/(employees|accounts|people)/.test(String(q.queryKey[0])) })
}

/** The account is locked after wrong passwords now (lockedUntil is UTC without a zone). */
export const lockedNow = (account: ListAccountsResponse | null | undefined, now: number) =>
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
