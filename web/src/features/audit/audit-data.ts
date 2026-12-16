import { useInfiniteQuery, type QueryKey } from '@tanstack/react-query'
import { format, parseISO } from 'date-fns'
import { enGB } from 'date-fns/locale'

/** A moment of the audit, such as "Sun 11 Oct, 09:47", in the browser's time; the API sends UTC without the Z. */
export const when = (utc: string) => format(parseISO(utc.endsWith('Z') ? utc : `${utc}Z`), 'EEE d MMM, HH:mm', { locale: enGB })

/** Rows asked for at once; "Load more" asks for the next slice of the same size. */
export const auditPageSize = 50

/** The results of audit.sign_in_log, in the order of the filter, with what the page calls them. */
export const signInResults = [
  { value: 'signed_in', label: 'Signed in' },
  { value: 'wrong_password', label: 'Wrong password' },
  { value: 'locked', label: 'Locked' },
  { value: 'not_active', label: 'Not active' },
  { value: 'unknown_user', label: 'Unknown user' },
] as const

export const resultLabel = (result: string) => signInResults.find((r) => r.value === result)?.label ?? result

/** The audited tables (ListAuditChanges.Tables in the API), by what they hold. */
export const auditTables = [
  { value: 'app.employees', label: 'Employees' },
  { value: 'app.accounts', label: 'Accounts' },
  { value: 'app.account_roles', label: 'Roles' },
  { value: 'app.projects', label: 'Projects' },
  { value: 'app.assignments', label: 'Assignments' },
  { value: 'app.hours_entries', label: 'Hours' },
  { value: 'app.months', label: 'Months' },
] as const

export const tableLabel = (table: string) => auditTables.find((t) => t.value === table)?.label ?? table

/** The filters both lists share: a period of company days ('' = open). */
export interface Period {
  from: string
  to: string
}

/**
 * Slices of an audit list one after another (SliceResponse with hasMore): the first on open, the next on "Load more".
 * A change of the filters is a new key, so the list starts again from its first slice.
 */
export function useSlices<T>(
  key: QueryKey,
  read: (page: number, signal: AbortSignal) => Promise<{ content: T[]; hasMore: boolean }>,
) {
  const query = useInfiniteQuery({
    queryKey: key,
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => read(pageParam, signal),
    getNextPageParam: (last, all) => (last.hasMore ? all.length + 1 : undefined),
  })
  return { ...query, rows: query.data?.pages.flatMap((p) => p.content) ?? [] }
}
