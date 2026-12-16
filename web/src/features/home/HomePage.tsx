import { useState } from 'react'
import { useGetWeek } from '@/api/endpoints/hours/hours'
import { useListMonths, useListMyMonths } from '@/api/endpoints/months/months'
import { useSession } from '@/app/useSession'
import { useToday } from '@/hooks/use-today'
import { monthName, plusDays, weekDays } from '@/lib/format'
import { AssignmentsCard } from './AssignmentsCard'
import { HomeHero } from './HomeHero'
import { MonthsCard } from './MonthsCard'
import { ThisWeekCard } from './ThisWeekCard'
import { WaitingCard } from './WaitingCard'

const said: Record<string, (m: string) => string> = {
  draft: (m) => `${m} is not sent yet.`,
  submitted: (m) => `${m} waits for a decision.`,
  approved: (m) => `${m} is approved.`,
  returned: (m) => `${m} came back with a comment - change it and send it again.`,
}

/** Today (design 26-28): the start page after signing in - the person, their week and months, and decisions waiting for them. */
export function HomePage() {
  const { me, can } = useSession()
  const today = useToday()
  const [hour] = useState(() => new Date().getHours())
  const records = can('record_own_hours')
  const decides = me.hasPeople || can('decide_without_supervisor')
  const week = useGetWeek(weekDays(today)[0], { query: { enabled: records } })
  const mine = useListMyMonths({ PageSize: 3 }, { query: { enabled: records } })
  const toApprove = useListMonths({ PageSize: 100 }, { query: { enabled: decides } })

  const thisMonth = `${today.slice(0, 7)}-01`
  const lastMonth = `${plusDays(thisMonth, -1).slice(0, 7)}-01`
  const statusOf = (m: string) => mine.data?.content.find((x) => x.month === m)?.status ?? 'draft'
  const waiting = toApprove.data?.content.length ?? 0
  const summary = [
    records && mine.data ? said[statusOf(lastMonth)]?.(monthName(lastMonth).split(' ')[0]) : '',
    records ? `${monthName(thisMonth).split(' ')[0]} is open - record the days as they come.` : '',
    waiting ? `${waiting} ${waiting === 1 ? 'month waits' : 'months wait'} for your approval.` : '',
  ]
    .filter(Boolean)
    .join(' ')

  return (
    <div className="space-y-5">
      <HomeHero name={me.person?.name ?? me.username} today={today} hour={hour} summary={summary || 'Nothing waits for you today.'} records={records} />
      <div className="grid gap-5 xl:grid-cols-3">
        {records && (
          <div className="space-y-5 xl:col-span-2">
            <ThisWeekCard week={week.data} today={today} />
            <MonthsCard months={[thisMonth, lastMonth]} list={mine.data?.content} supervisor={me.person?.supervisorName ?? null} />
          </div>
        )}
        <div className="space-y-5">
          <WaitingCard today={today} toApprove={{ list: toApprove.data?.content, loading: toApprove.isLoading }} />
          {records && <AssignmentsCard today={today} />}
        </div>
      </div>
    </div>
  )
}
