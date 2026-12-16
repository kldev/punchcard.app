import { addMonths, format, parseISO } from 'date-fns'
import { ChevronLeftIcon, ChevronRightIcon } from 'lucide-react'
import { cn } from 'cn'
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
import { PeopleReport } from './PeopleReport'
import { WithoutPeopleReport } from './WithoutPeopleReport'

type Tab = 'all' | 'without' | 'week' | 'mine'
type Period = 'week' | 'month'

/** yyyy-MM moved by months. */
const monthPlus = (month: string, by: number) => format(addMonths(parseISO(`${month}-01`), by), 'yyyy-MM')

/**
 * Reports (design 15-17): everybody sees their own hours; a supervisor also their people's week; a manager and an owner
 * the project reports. Every report but My hours covers a week or a month (the switch in the header); the tab and the
 * period are in the address (/reports?tab=week&week=2026-12-07, /reports?tab=all&period=month&month=2026-11). Without
 * them: last week; a month without one: last month. Switching keeps the place: a week goes to the month of its Sunday,
 * a month to its first week.
 */
export function ReportsPage() {
  const { me, can } = useSession()
  const today = useToday()
  const { search } = useLocation()
  const projects = can('open_project_reports')
  const tabs: { id: Tab; label: string }[] = [
    ...(projects ? ([{ id: 'all', label: 'All projects' }, { id: 'without', label: 'Projects without people' }] as const) : []),
    ...(projects || me.hasPeople ? ([{ id: 'week', label: 'People' }] as const) : []),
    { id: 'mine', label: 'My hours' },
  ]
  const tab = tabs.find((t) => t.id === search.get('tab'))?.id ?? tabs[0].id
  const thisMonth = `${today.slice(0, 7)}-01`
  const lastMonth = `${plusDays(thisMonth, -1).slice(0, 7)}-01`
  const period: Period = search.get('period') === 'month' ? 'month' : 'week'
  const monday = weekDays(search.get('week') ?? plusDays(today, -7))[0]
  const days = weekDays(monday)
  const asked = search.get('month') ?? ''
  const month = /^\d{4}-\d{2}$/.test(asked) ? asked : lastMonth.slice(0, 7)
  const from = period === 'week' ? days[0] : `${month}-01`
  const to = period === 'week' ? days[6] : plusDays(`${monthPlus(month, 1)}-01`, -1)

  function go(next: { tab?: Tab; period?: Period; week?: string; month?: string }) {
    const p = next.period ?? period
    const params = new URLSearchParams({ tab: next.tab ?? tab })
    if (p === 'month') {
      params.set('period', 'month')
      params.set('month', next.month ?? month)
    } else params.set('week', next.week ?? monday)
    navigate(`/reports?${params}`, { replace: true })
  }
  const switchTo = (p: Period) =>
    p === 'month' ? go({ period: p, month: days[6].slice(0, 7) }) : go({ period: p, week: weekDays(`${month}-01`)[0] })
  const step = (by: number) => (period === 'week' ? go({ week: plusDays(monday, 7 * by) }) : go({ month: monthPlus(month, by) }))

  return (
    <div className="space-y-5">
      <PageHeader
        eyebrow={projects ? 'Projects · everyone' : 'My work'}
        title="Reports"
        description="Hours are counted from the entries, so reports always match the sheets. Approved and not yet approved hours are shown apart."
        actions={
          tab !== 'mine' && (
            <div className="flex flex-wrap items-center gap-2">
              <div role="group" aria-label="Period" className="flex rounded-md border bg-card p-0.5">
                {(['week', 'month'] as const).map((p) => (
                  <Button
                    key={p}
                    variant="ghost"
                    size="sm"
                    aria-pressed={period === p}
                    className={cn('capitalize', period === p && 'bg-primary text-primary-foreground hover:bg-primary/90 hover:text-primary-foreground')}
                    onClick={() => period !== p && switchTo(p)}
                  >
                    {p}
                  </Button>
                ))}
              </div>
              <div className="flex items-center rounded-md border bg-card">
                <Button variant="ghost" size="icon" aria-label={`Previous ${period}`} onClick={() => step(-1)}>
                  <ChevronLeftIcon />
                </Button>
                <span className="min-w-32 px-2 text-center font-mono text-sm">
                  {period === 'week' ? `${shortDay(days[0])} – ${shortDay(days[6])}` : monthName(month)}
                </span>
                <Button variant="ghost" size="icon" aria-label={`Next ${period}`} onClick={() => step(1)}>
                  <ChevronRightIcon />
                </Button>
              </div>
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
            <AllProjectsReport from={from} to={to} />
          </TabsContent>
        )}
        {projects && (
          <TabsContent value="without" className="pt-4">
            <WithoutPeopleReport from={from} to={to} />
          </TabsContent>
        )}
        {(projects || me.hasPeople) && (
          <TabsContent value="week" className="pt-4">
            <PeopleReport from={from} to={to} period={period} />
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
