import { useState } from 'react'
import { SendIcon, Undo2Icon } from 'lucide-react'
import { toast } from 'sonner'
import { useCommentOnMyMonth, useGetMyMonth, useTakeBackMonth } from '@/api/endpoints/months/months'
import { useSession } from '@/app/useSession'
import { Conversation } from '@/components/hours/Conversation'
import { MonthStatusBadge } from '@/components/hours/MonthStatusBadge'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useToday } from '@/hooks/use-today'
import { showError } from '@/lib/errors'
import { monthName } from '@/lib/format'
import { describe } from './describe'
import { MonthByWeek } from './MonthByWeek'
import { periodOf, useMonthChanged } from './months-data'
import { SendMonthDialog } from './SendMonthDialog'

/** One own month (GET /api/my/months/{month}): status, hours by week, the conversation, Send or Take back. */
export function MonthDetail({ month }: { month: string }) {
  const { me } = useSession()
  const read = useGetMyMonth(month)
  const takeBack = useTakeBackMonth()
  const comment = useCommentOnMyMonth()
  const changed = useMonthChanged()
  const [sending, setSending] = useState(false)
  const today = useToday()

  if (read.isPending) return <Skeleton className="h-96 w-full rounded-xl" />
  if (read.isError)
    return (
      <Card>
        <CardContent className="py-8 text-sm text-destructive">
          {read.error instanceof Error ? read.error.message : 'The month did not load.'}{' '}
          <Button variant="link" className="px-0" onClick={() => void read.refetch()}>
            Try again
          </Button>
        </CardContent>
      </Card>
    )

  const m = read.data
  const name = monthName(m.month).split(' ')[0]
  // the rules of app.month_act, shown before the API refuses: 51040 and 51041
  const notYet = today < periodOf(m.month).To ? `A month is sent on its last day or later.` : Number(m.hours) === 0 ? 'No hours to send yet.' : undefined
  const addComment = (text: string) =>
    comment
      .mutateAsync({ month, data: { comment: text } })
      .then(() => changed().then(() => true))
      .catch((error: unknown) => (showError(error), false))

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex flex-wrap items-center gap-3 font-heading text-xl">
          {monthName(m.month)} <MonthStatusBadge status={m.status} />
        </CardTitle>
        <CardDescription>
          {describe(m)}
          {(m.status === 'draft' || m.status === 'returned') && notYet && <span className="block text-xs">{notYet}</span>}
        </CardDescription>
        <CardAction>
          {(m.status === 'draft' || m.status === 'returned') && (
            <Button onClick={() => setSending(true)} disabled={!!notYet} title={notYet}>
              <SendIcon /> Send {name}
            </Button>
          )}
          {m.status === 'submitted' && (
            <Button
              variant="outline"
              disabled={takeBack.isPending}
              onClick={() =>
                takeBack.mutate(
                  { month, data: { rowVersion: m.rowVersion } },
                  { onSuccess: () => toast.success(`${monthName(m.month)} taken back.`), onError: showError, onSettled: () => void changed() },
                )
              }
            >
              <Undo2Icon /> Take back
            </Button>
          )}
        </CardAction>
      </CardHeader>
      <CardContent className="space-y-6">
        <MonthByWeek month={month} />
        <section className="space-y-2">
          <h3 className="font-mono text-[0.6875rem] tracking-[0.08em] text-primary/70 uppercase">Conversation</h3>
          <Conversation items={m.comments} meId={me.id} onAdd={addComment} busy={comment.isPending} />
        </section>
      </CardContent>
      <SendMonthDialog month={month} rowVersion={m.rowVersion} open={sending} onClose={() => setSending(false)} />
    </Card>
  )
}
