import { useEffect, useState } from 'react'
import { SaveIcon, SendIcon, Undo2Icon } from 'lucide-react'
import { useGetWeek } from '@/api/endpoints/hours/hours'
import { navigate, useLocation } from '@/app/router'
import { HoursSheet } from '@/components/hours/HoursSheet'
import { SheetLegend } from '@/components/hours/SheetLegend'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { SendMonthDialog } from '@/features/months/SendMonthDialog'
import { periodOf } from '@/features/months/months-data'
import { useToday } from '@/hooks/use-today'
import { monthName, plusDays, shortDay, weekDays, weekOf } from '@/lib/format'
import { IssuesPanel } from './IssuesPanel'
import { LeaveWeekDialog } from './LeaveWeekDialog'
import { useSaveSheet } from './useSaveSheet'
import { useWeekSheet } from './useWeekSheet'
import { WeekHeader } from './WeekHeader'

/** My week (design 04-08): the week is in the address (/week?week=2026-10-05), this week without it. */
export function WeekPage() {
  const today = useToday()
  const { search } = useLocation()
  const monday = weekDays(search.get('week') ?? today)[0]
  return <Week key={monday} monday={monday} today={today} />
}

function Week({ monday, today }: { monday: string; today: string }) {
  const week = useGetWeek(monday)
  const sheet = useWeekSheet(week.data, today)
  const save = useSaveSheet(monday, sheet)
  const [pending, setPending] = useState<string | null>(null)
  const [sending, setSending] = useState(false)
  const days = weekDays(monday)
  const rows = (week.data?.rows ?? []).map((r) => ({ code: r.projectCode, name: r.projectName }))
  const months = week.data?.months ?? []
  // the last month of the week that may be sent now: open, and past its last day (51040)
  const sendable = months.findLast((m) => (m.status === 'draft' || m.status === 'returned') && periodOf(m.first).To <= today)

  const open = (day: string) => navigate(day === today ? '/week' : `/week?week=${weekDays(day)[0]}`)
  const goTo = (day: string) => (sheet.changes ? setPending(day) : open(day))
  const go = (target: 'previous' | 'this' | 'next') => goTo(target === 'this' ? today : plusDays(monday, target === 'next' ? 7 : -7))

  // Ctrl+S saves, Ctrl+Z undoes, Page Up / Page Down change the week.
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      const mod = e.ctrlKey || e.metaKey
      if (mod && e.key.toLowerCase() === 's') {
        e.preventDefault()
        save.run()
      } else if (mod && e.key.toLowerCase() === 'z' && !(e.target instanceof HTMLTextAreaElement)) {
        e.preventDefault()
        sheet.undo()
      } else if (e.key === 'PageUp') go('previous')
      else if (e.key === 'PageDown') go('next')
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  })

  const actions = (
    <>
      <span className="min-w-20 text-right text-sm text-muted-foreground" aria-live="polite">
        {sheet.changes === 0 ? 'No changes' : sheet.changes === 1 ? '1 change' : `${sheet.changes} changes`}
      </span>
      <Button variant="outline" onClick={sheet.undo} disabled={!sheet.canUndo}>
        <Undo2Icon /> Undo
      </Button>
      <Button onClick={save.run} disabled={sheet.changes === 0 || save.busy}>
        <SaveIcon /> Save
      </Button>
      <Button variant="secondary" onClick={() => setSending(true)} disabled={!sendable || sheet.changes > 0} title={sheet.changes ? 'Save first' : undefined}>
        <SendIcon /> Send {sendable ? monthName(sendable.first).split(' ')[0] : 'month'}
      </Button>
    </>
  )

  return (
    <div className="space-y-4">
      <WeekHeader days={days} months={months} today={today} onGo={go} actions={actions} />

      {week.isPending ? (
        <Skeleton className="h-56 w-full rounded-lg" />
      ) : week.isError ? (
        <div role="alert" className="rounded-lg border border-deduction/40 bg-deduction/5 p-4 text-sm">
          {week.error instanceof Error ? week.error.message : 'The week did not load.'}{' '}
          <Button variant="link" className="px-0" onClick={() => void week.refetch()}>
            Try again
          </Button>
        </div>
      ) : rows.length === 0 ? (
        <div className="rounded-lg border border-dashed bg-card/60 p-10 text-center text-sm text-muted-foreground">
          You are not assigned to any project this week, so there is nothing to record.
        </div>
      ) : (
        <HoursSheet label={`My hours, week ${weekOf(monday)}`} rows={rows} days={days} cell={sheet.cell} onType={sheet.type} onRevert={sheet.revert} onNote={sheet.annotate} today={today} />
      )}

      <IssuesPanel problems={sheet.problems} conflicts={sheet.conflicts} names={new Map(rows.map((r) => [r.code, r.name]))} onResolve={sheet.resolve} />

      <div className="flex flex-wrap items-start justify-between gap-4">
        <SheetLegend />
        <ul className="space-y-0.5 text-xs text-muted-foreground">
          {(week.data?.rows ?? []).flatMap((r) =>
            r.assigned.map((a) => (
              <li key={`${r.projectCode}-${a.from}`}>
                <span className="font-mono">{r.projectCode}</span> assigned {shortDay(a.from)} – {a.to ? shortDay(a.to) : 'open end'}
              </li>
            )),
          )}
        </ul>
      </div>

      <LeaveWeekDialog
        changes={sheet.changes}
        open={pending !== null}
        onStay={() => setPending(null)}
        onLeave={() => {
          if (pending) open(pending)
          setPending(null)
        }}
      />
      {sendable && <SendMonthDialog month={sendable.first} rowVersion={sendable.rowVersion} open={sending} onClose={() => setSending(false)} />}
    </div>
  )
}
