import { useQueryClient } from '@tanstack/react-query'
import { getListMyNotificationsQueryKey, listMyNotifications, useCountUnreadNotifications } from '@/api/endpoints/notifications/notifications'
import { useSlices } from '@/hooks/use-slices'

/**
 * Nobody is told of their own actions, so what changes the count comes from other people: the bell asks again every
 * minute and when the person comes back to the tab, a small read (GET /api/my/notifications/unread).
 */
export function useUnread() {
  const unread = useCountUnreadNotifications({ query: { refetchInterval: 60_000, refetchOnWindowFocus: true } })
  return Number(unread.data?.unread ?? 0)
}

const params = { PageSize: 25 }

/** The person's notifications, newest first, 25 at a time with "Load more"; read only while the drawer is open. */
export function useNotificationList(open: boolean) {
  return useSlices([...getListMyNotificationsQueryKey(params), open], (page, signal) =>
    open ? listMyNotifications({ ...params, Page: page }, { signal }) : Promise.resolve({ content: [], hasMore: false }),
  )
}

/** After marking or deleting: the list and the count read again. */
export function useNotificationsChanged() {
  const client = useQueryClient()
  return () => client.invalidateQueries({ predicate: (q) => String(q.queryKey[0]).startsWith('/api/my/notifications') })
}
