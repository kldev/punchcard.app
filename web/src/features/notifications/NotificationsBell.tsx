import { useState } from 'react'
import { BellIcon, CalendarCheckIcon, FolderKanbanIcon, XIcon, type LucideIcon } from 'lucide-react'
import { cn } from 'cn'
import { useDeleteNotification, useDeleteNotifications, useReadNotification, useReadNotifications } from '@/api/endpoints/notifications/notifications'
import type { ListMyNotificationsResponse } from '@/api/models'
import { navigate } from '@/app/router'
import { useSession } from '@/app/useSession'
import { Button } from '@/components/ui/button'
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Skeleton } from '@/components/ui/skeleton'
import { showError } from '@/lib/errors'
import { dayTime } from '@/lib/format'
import { useNotificationList, useNotificationsChanged, useUnread } from './notifications-data'

const kindIcon: Record<string, LucideIcon> = { month: CalendarCheckIcon, assignment: FolderKanbanIcon }

/**
 * The bell in the top bar: the count of unread notifications; a click opens the drawer with the list, newest first.
 * A notification opens its page and is marked read; × deletes it; Mark all as read, Clear all. An owner acting as
 * somebody reads their list and changes nothing (the API refuses it too, 51310).
 */
export function NotificationsBell() {
  const { me } = useSession()
  const acting = me.actedBy != null
  const unread = useUnread()
  const [open, setOpen] = useState(false)
  const list = useNotificationList(open)
  const changed = useNotificationsChanged()
  const options = { mutation: { onSuccess: () => void changed(), onError: showError } }
  const readOne = useReadNotification(options)
  const readAll = useReadNotifications(options)
  const deleteOne = useDeleteNotification(options)
  const deleteAll = useDeleteNotifications(options)

  function go(n: ListMyNotificationsResponse) {
    if (!acting && !n.readAt) readOne.mutate({ id: Number(n.id) })
    setOpen(false)
    navigate(n.link)
  }

  return (
    <Sheet open={open} onOpenChange={setOpen}>
      <Button variant="ghost" size="icon" className="relative" aria-label={unread ? `Notifications: ${unread} new` : 'Notifications'} onClick={() => setOpen(true)}>
        <BellIcon />
        {unread > 0 && (
          <span className="absolute top-1 right-1 grid min-w-4 place-items-center rounded-full bg-deduction px-1 font-mono text-[0.625rem] leading-4 text-white">
            {unread > 99 ? '99+' : unread}
          </span>
        )}
      </Button>
      <SheetContent side="right" className="gap-0 p-0 sm:max-w-md">
        <SheetHeader className="border-b px-4 py-3">
          <SheetTitle>Notifications</SheetTitle>
          <SheetDescription>{unread ? `${unread} new` : 'All read'}</SheetDescription>
          {!acting && (
            <div className="flex gap-2 pt-1">
              <Button variant="outline" size="sm" disabled={!unread || readAll.isPending} onClick={() => readAll.mutate()}>
                Mark all as read
              </Button>
              <Button variant="outline" size="sm" disabled={list.rows.length === 0 || deleteAll.isPending} onClick={() => deleteAll.mutate()}>
                Clear all
              </Button>
            </div>
          )}
        </SheetHeader>
        <div className="flex-1 overflow-y-auto">
          {list.isPending ? (
            <Skeleton className="m-4 h-24" />
          ) : list.rows.length === 0 ? (
            <p className="px-4 py-6 text-center text-sm text-muted-foreground">Nothing new.</p>
          ) : (
            <ul aria-label="Notifications" className="divide-y">
              {list.rows.map((n) => {
                const Icon = kindIcon[n.kind] ?? BellIcon
                return (
                  <li key={n.id} className={cn('group relative', !n.readAt && 'bg-signal/10')}>
                    <button type="button" onClick={() => go(n)} className="flex w-full gap-3 px-4 py-3 pr-10 text-left outline-none hover:bg-accent focus-visible:bg-accent">
                      <span className="mt-0.5 grid size-8 shrink-0 place-items-center rounded-md bg-secondary text-primary">
                        <Icon className="size-4" />
                      </span>
                      <span className="min-w-0 flex-1">
                        <span className="block text-sm font-medium">{n.title}</span>
                        {n.detail && <span className="block text-sm break-words text-muted-foreground">{n.detail}</span>}
                        <span className="mt-0.5 block font-mono text-[0.6875rem] text-muted-foreground/80">{dayTime(`${n.createdAt}Z`)}</span>
                      </span>
                      {!n.readAt && <span aria-label="new" className="mt-2 size-2 shrink-0 rounded-full bg-signal" />}
                    </button>
                    {!acting && (
                      <Button
                        variant="ghost"
                        size="icon-xs"
                        aria-label={`Delete: ${n.title}`}
                        className="absolute top-2 right-2"
                        onClick={() => deleteOne.mutate({ id: Number(n.id) })}
                      >
                        <XIcon />
                      </Button>
                    )}
                  </li>
                )
              })}
            </ul>
          )}
          {list.hasNextPage && (
            <div className="p-3">
              <Button variant="outline" className="w-full" onClick={() => void list.fetchNextPage()} disabled={list.isFetchingNextPage}>
                Load more
              </Button>
            </div>
          )}
        </div>
      </SheetContent>
    </Sheet>
  )
}
