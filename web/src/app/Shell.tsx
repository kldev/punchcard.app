import { useEffect } from 'react'
import { SidebarInset, SidebarProvider } from '@/components/ui/sidebar'
import { ActingBar } from './ActingBar'
import { AppSidebar } from './AppSidebar'
import { AppToolbar } from './AppToolbar'
import { EmptySection } from './EmptySection'
import { navigate, useLocation } from './router'
import { sectionAt, sections } from './sections'
import { useSession } from './useSession'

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
    <>
      <ActingBar />
      <SidebarProvider>
        <AppSidebar current={section.id} />
        <SidebarInset className="min-w-0">
          <AppToolbar section={section} />
          <main className="mx-auto w-full max-w-[110rem] flex-1 p-4 sm:p-6 lg:p-8">
            <EmptySection key={section.id} section={section} />
          </main>
        </SidebarInset>
      </SidebarProvider>
    </>
  )
}
