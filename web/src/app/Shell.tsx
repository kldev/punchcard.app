import { useEffect, type ReactNode } from 'react'
import { SidebarInset, SidebarProvider } from '@/components/ui/sidebar'
import { ActingBar } from './ActingBar'
import { AppSidebar } from './AppSidebar'
import { AppToolbar } from './AppToolbar'
import { EmptySection } from './EmptySection'
import { HomePage } from '@/features/home/HomePage'
import { AccountPage } from '@/features/account/AccountPage'
import { MonthsPage } from '@/features/months/MonthsPage'
import { ReportsPage } from '@/features/reports/ReportsPage'
import { ProjectsPage } from '@/features/projects/ProjectsPage'
import { ApprovalsPage } from '@/features/approvals/ApprovalsPage'
import { AuditPage } from '@/features/audit/AuditPage'
import { PeoplePage } from '@/features/people/PeoplePage'
import { WeekPage } from '@/features/week/WeekPage'
import { navigate, useLocation } from './router'
import { sectionAt, sections, type SectionId } from './sections'
import { useSession } from './useSession'

/** The screens built so far; every other section is an empty page with its header. */
const pages: Partial<Record<SectionId, () => ReactNode>> = {
  home: () => <HomePage />,
  profile: () => <AccountPage />,
  week: () => <WeekPage />,
  months: () => <MonthsPage />,
  accounts: () => <PeoplePage />,
  approvals: () => <ApprovalsPage />,
  projects: () => <ProjectsPage />,
  reports: () => <ReportsPage />,
  audit: () => <AuditPage />,
}

/** The app for a signed-in person: sidebar, top bar and the screen of the address. */
export function Shell() {
  const session = useSession()
  const { pathname } = useLocation()
  const found = sectionAt(pathname)
  // an unknown address, or a screen the person may not open, falls back to Today
  const section = found?.visible(session) ? found : sections[0]

  useEffect(() => {
    if (section.path !== pathname) navigate(section.path, { replace: true })
  }, [section.path, pathname])

  useEffect(() => {
    document.title = `${section.label} · Punchcard`
  }, [section.label])

  return (
    <SidebarProvider>
      <AppSidebar current={section.id} />
      <SidebarInset className="min-w-0">
        {/* in the column, not above the layout: the sidebar is fixed and would cover the start of the bar */}
        <ActingBar />
        <AppToolbar section={section} />
        <main className="mx-auto w-full max-w-[110rem] flex-1 p-4 sm:p-6 lg:p-8">
          {pages[section.id]?.() ?? <EmptySection key={section.id} section={section} />}
        </main>
      </SidebarInset>
    </SidebarProvider>
  )
}
