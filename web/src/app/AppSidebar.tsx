import {
  Sidebar,
  SidebarContent,
  SidebarFooter,
  SidebarGroup,
  SidebarGroupContent,
  SidebarGroupLabel,
  SidebarHeader,
  SidebarMenu,
  SidebarMenuBadge,
  SidebarMenuButton,
  SidebarMenuItem,
  useSidebar,
} from '@/components/ui/sidebar'
import { useToday } from '@/hooks/use-today'
import { day, weekOf } from '@/lib/format'
import { Logo } from './Logo'
import { sectionGroups, sections, type SectionId } from './sections'
import { useCounters } from './useCounters'
import { useSession } from './useSession'

/**
 * The navy menu: the sections the person may open, by group, with a counter of what waits for the person; on a narrow
 * screen a sheet that closes on a move.
 */
export function AppSidebar({ current }: { current: SectionId }) {
  const session = useSession()
  const today = useToday()
  const counters = useCounters(session)
  const { setOpenMobile } = useSidebar()

  return (
    <Sidebar collapsible="icon">
      <SidebarHeader className="px-3 pt-4 pb-3">
        <a
          href="/"
          onClick={() => setOpenMobile(false)}
          className="flex items-center gap-2.5 rounded-md outline-none focus-visible:ring-2 focus-visible:ring-sidebar-ring"
        >
          <span className="grid size-8 shrink-0 place-items-center rounded-md bg-signal text-signal-foreground">
            <Logo className="size-5 text-sidebar" />
          </span>
          <span className="grid leading-tight group-data-[collapsible=icon]:hidden">
            <span className="font-heading text-[1.0625rem] font-semibold tracking-tight text-sidebar-accent-foreground">Punchcard</span>
            <span className="font-mono text-[0.625rem] tracking-[0.14em] text-sidebar-foreground/60 uppercase">hours on projects</span>
          </span>
        </a>
      </SidebarHeader>

      <SidebarContent>
        {sectionGroups.map((group) => {
          const items = sections.filter((s) => s.group === group && s.visible(session))
          if (items.length === 0) return null
          return (
            <SidebarGroup key={group}>
              <SidebarGroupLabel className="font-mono text-[0.625rem] tracking-[0.16em] text-sidebar-foreground/45 uppercase">{group}</SidebarGroupLabel>
              <SidebarGroupContent>
                <SidebarMenu>
                  {items.map((s) => {
                    const active = s.id === current
                    const count = counters[s.id]
                    return (
                      <SidebarMenuItem key={s.id}>
                        <SidebarMenuButton
                          isActive={active}
                          tooltip={s.label}
                          render={<a href={s.path} aria-current={active ? 'page' : undefined} onClick={() => setOpenMobile(false)} />}
                          className="text-sidebar-foreground/80 data-active:text-sidebar-accent-foreground data-active:[&_svg]:text-signal"
                        >
                          <s.icon />
                          <span>{s.label}</span>
                        </SidebarMenuButton>
                        {count && (
                          <SidebarMenuBadge aria-label={`${count} waiting`} className="rounded-full bg-signal/20 font-mono text-[0.6875rem] text-signal">
                            {count}
                          </SidebarMenuBadge>
                        )}
                      </SidebarMenuItem>
                    )
                  })}
                </SidebarMenu>
              </SidebarGroupContent>
            </SidebarGroup>
          )
        })}
      </SidebarContent>

      <SidebarFooter className="border-t border-sidebar-border px-3 py-3 group-data-[collapsible=icon]:hidden">
        <p className="font-mono text-[0.625rem] tracking-[0.14em] text-sidebar-foreground/50 uppercase">Today · week {weekOf(today)}</p>
        <p className="text-sm text-sidebar-accent-foreground">{day(today)}</p>
      </SidebarFooter>
    </Sidebar>
  )
}
