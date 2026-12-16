import { Separator } from '@/components/ui/separator'
import { SidebarTrigger } from '@/components/ui/sidebar'
import { useToday } from '@/hooks/use-today'
import { shortDay, weekOf } from '@/lib/format'
import { NotificationsBell } from '@/features/notifications/NotificationsBell'
import { AccountMenu } from './AccountMenu'
import type { Section } from './sections'

/** Top bar: menu toggle, where you are, today, the notifications and the signed-in person. */
export function AppToolbar({ section }: { section: Section }) {
  const today = useToday()
  return (
    <header className="sticky top-0 z-20 flex h-14 items-center gap-3 border-b bg-background/90 px-4 backdrop-blur supports-[backdrop-filter]:bg-background/75">
      <SidebarTrigger className="-ml-1" />
      <Separator orientation="vertical" className="h-5" />
      <p className="truncate text-sm">
        <span className="text-muted-foreground">{section.group} / </span>
        <span className="font-medium">{section.label}</span>
      </p>
      <div className="ml-auto flex items-center gap-2">
        <span className="hidden items-center gap-2 rounded-full border bg-card px-3 py-1 text-xs sm:flex">
          <span className="size-2 rounded-full bg-signal" />
          Today <span className="font-medium">{shortDay(today)}</span> · week {weekOf(today)}
        </span>
        <Separator orientation="vertical" className="h-5" />
        <NotificationsBell />
        <AccountMenu />
      </div>
    </header>
  )
}
