import { ChevronLeftIcon, ChevronRightIcon } from 'lucide-react'
import { navigate, useLocation } from '@/app/router'
import { PageHeader } from '@/app/PageHeader'
import { useSession } from '@/app/useSession'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { MonthByWeek } from '@/features/months/MonthByWeek'
import { useToday } from '@/hooks/use-today'
import { monthName, plusDays, shortDay, weekDays } from '@/lib/format'
import { AllProjectsReport } from './AllProjectsReport'
import { WeekReport } from './WeekReport'
import { WithoutPeopleReport } from './WithoutPeopleReport'

type Tab = 'all' | 'without' | 'week' | 'mine'

/**
 * Reports (design 15-17): everybody sees their own hours; a supervisor also their people's week; a manager and an owner
 * the project reports. The tab and the week are in the address (/reports?tab=week&week=2026-12-07); last week without it.
 */
export function ReportsPage() {
  const { me, can } = useSession()
  const today = useToday()
  const { search } = useLocation()
  const projects = can('open_project_reports')
  const tabs: { id: Tab; label: string }[] = [
    ...(projects ? ([{ id: 'all', label: 'All projects' }, { id: 'without', label: 'Projects without people' }] as const) : []),
    ...(projects || me.hasPeople ? ([{ id: 'week', label: 'Week' }] as const) : []),
    { id: 'mine', label: 'My hours' },
  ]
  const tab = tabs.find((t) => t.id === search.get('tab'))?.id ?? tabs[0].id
  const monday = weekDays(search.get('week') ?? plusDays(today, -7))[0]
  const days = weekDays(monday)
  const go = (next: { tab?: Tab; week?: string }) => navigate(`/reports?${new URLSearchParams({ tab: next.tab ?? tab, week: next.week ?? monday })}`, { replace: true })
  const thisMonth = `${today.slice(0, 7)}-01`
  const lastMonth = `${plusDays(thisMonth, -1).slice(0, 7)}-01`

  return (
    <div className="space-y-5">
      <PageHeader
        eyebrow={projects ? 'Projects · everyone' : 'My work'}
        title="Reports"
        description="Hours are counted from the entries, so reports always match the sheets. Approved and not yet approved hours are shown apart."
        actions={
          tab !== 'mine' && (
            <div className="flex items-center rounded-md border bg-card">
              <Button variant="ghost" size="icon" aria-label="Previous week" onClick={() => go({ week: plusDays(monday, -7) })}>
                <ChevronLeftIcon />
              </Button>
              <span className="px-2 font-mono text-sm">
                {shortDay(days[0])} – {shortDay(days[6])}
              </span>
              <Button variant="ghost" size="icon" aria-label="Next week" onClick={() => go({ week: plusDays(monday, 7) })}>
                <ChevronRightIcon />
              </Button>
            </div>
          )
        }
      />
      <Tabs value={tab} onValueChange={(v) => go({ tab: v as Tab })}>
        <TabsList>
          {tabs.map((t) => (
            <TabsTrigger key={t.id} value={t.id}>
              {t.label}
            </TabsTrigger>
          ))}
        </TabsList>
        {projects && (
          <TabsContent value="all" className="pt-4">
            <AllProjectsReport from={days[0]} to={days[6]} />
          </TabsContent>
        )}
        {projects && (
          <TabsContent value="without" className="pt-4">
            <WithoutPeopleReport from={days[0]} to={days[6]} />
          </TabsContent>
        )}
        {(projects || me.hasPeople) && (
          <TabsContent value="week" className="pt-4">
            <WeekReport monday={monday} />
          </TabsContent>
        )}
        <TabsContent value="mine" className="grid gap-5 pt-4 xl:grid-cols-2">
          {[lastMonth, thisMonth].map((m) => (
            <Card key={m}>
              <CardHeader>
                <CardTitle>{monthName(m)}</CardTitle>
                <CardDescription>Your hours by project and week.</CardDescription>
              </CardHeader>
              <CardContent>
                <MonthByWeek month={m} />
              </CardContent>
            </Card>
          ))}
        </TabsContent>
      </Tabs>
    </div>
  )
}
