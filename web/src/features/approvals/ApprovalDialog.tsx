import { useState } from 'react'
import { CheckIcon, CornerUpLeftIcon, MessageSquareIcon } from 'lucide-react'
import { useGetMonth } from '@/api/endpoints/months/months'
import type { ListMonthsResponse } from '@/api/models'
import { FormDialog } from '@/components/common/FormDialog'
import { Conversation } from '@/components/hours/Conversation'
import { HoursSheet } from '@/components/hours/HoursSheet'
import { Button } from '@/components/ui/button'
import { DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Skeleton } from '@/components/ui/skeleton'
import { Textarea } from '@/components/ui/textarea'
import { useToday } from '@/hooks/use-today'
import { day, hours, monthName, shortDay } from '@/lib/format'
import { monthDays, sheetOf } from './approvals-data'
import { useDecision } from './useDecision'

/** Wide dialog: the whole month read-only, entries saved since the last return marked, the conversation, Approve or Return. */
export function ApprovalDialog({ month, meId, onClose }: { month: ListMonthsResponse | null; meId: string; onClose: () => void }) {
  return (
    <FormDialog open={month !== null} onClose={onClose} className="max-h-[94vh] overflow-y-auto sm:max-w-[min(96vw,90rem)]">
      {month && <Approval of={month} meId={meId} onClose={onClose} />}
    </FormDialog>
  )
}

function Approval({ of, meId, onClose }: { of: ListMonthsResponse; meId: string; onClose: () => void }) {
  const read = useGetMonth(Number(of.employeeId), of.month)
  const today = useToday()
  const [text, setText] = useState('')
  const decision = useDecision(read.data, onClose)
  const m = read.data
  const name = of.employeeName
  const sheet = m && sheetOf(m)
  const trimmed = text.trim()

  return (
    <>
      <DialogHeader>
        <DialogTitle>
          {name} · {monthName(of.month)}
        </DialogTitle>
        <DialogDescription>
          Sent {shortDay(of.statusChangedAt.slice(0, 10))}, {hours(of.hours)} in all. Approving needs no comment; returning needs one.
        </DialogDescription>
      </DialogHeader>

      {!m || !sheet ? (
        <Skeleton className="h-40 w-full rounded-lg" />
      ) : (
        <>
          <HoursSheet label={`Hours of ${name}, ${monthName(of.month)}`} rows={sheet.rows} days={monthDays(of.month)} cell={sheet.cell} today={today} compact />
          <div className="grid gap-6 lg:grid-cols-2">
            <section className="space-y-2">
              <h3 className="font-mono text-[0.6875rem] tracking-[0.08em] text-primary/70 uppercase">Since your return</h3>
              {!m.returnedAt ? (
                <p className="text-sm text-muted-foreground">First time sent - check the whole month.</p>
              ) : sheet.changed.length === 0 ? (
                <p className="text-sm text-muted-foreground">Returned {day(m.returnedAt.slice(0, 10))}; nothing was written since - sent again as it was.</p>
              ) : (
                <ul className="space-y-1 text-sm">
                  {sheet.changed.map((e) => (
                    <li key={e.projectCode + e.day} className="flex items-center gap-2">
                      <span className="size-3 rounded-sm ring-2 ring-[#d6810c]" />
                      <span className="font-mono text-xs">{e.projectCode}</span> {shortDay(e.day)}: <span className="font-mono font-medium">{hours(e.hours)}</span>
                    </li>
                  ))}
                  <li className="pt-1 text-xs text-muted-foreground">Only these cells were written since the return - the rest you already checked.</li>
                </ul>
              )}
              {m.longDays.length > 0 && (
                <p className="text-sm text-[#b86c06]">Over 12 hours: {m.longDays.map((d) => `${shortDay(d.day)} (${hours(d.hours)})`).join(', ')}.</p>
              )}
            </section>
            <section className="space-y-2">
              <h3 className="font-mono text-[0.6875rem] tracking-[0.08em] text-primary/70 uppercase">Conversation</h3>
              <Conversation items={m.comments} meId={meId} />
              <Textarea aria-label="Your comment" placeholder="Comment - required to return, optional to approve" value={text} onChange={(e) => setText(e.target.value)} rows={2} />
            </section>
          </div>
        </>
      )}

      <DialogFooter>
        <Button variant="outline" onClick={onClose}>
          Close
        </Button>
        <Button variant="outline" disabled={!m || !trimmed || decision.busy} onClick={() => void decision.add(trimmed).then((ok) => ok && setText(''))}>
          <MessageSquareIcon /> Comment only
        </Button>
        <Button variant="outline" className="text-deduction" disabled={!m || !trimmed || decision.busy} title={trimmed ? undefined : 'Write what to change'} onClick={() => decision.decide('return', trimmed)}>
          <CornerUpLeftIcon /> Return
        </Button>
        <Button disabled={!m || decision.busy} onClick={() => decision.decide('approve', trimmed)}>
          <CheckIcon /> Approve
        </Button>
      </DialogFooter>
    </>
  )
}
