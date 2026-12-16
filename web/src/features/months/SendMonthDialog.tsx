import { useState } from 'react'
import { useSendMonth } from '@/api/endpoints/months/months'
import { useMyHours } from '@/api/endpoints/reports/reports'
import { DialogForm, FormDialog } from '@/components/common/FormDialog'
import { Field } from '@/components/common/Field'
import { Textarea } from '@/components/ui/textarea'
import { showError } from '@/lib/errors'
import { hours, monthName } from '@/lib/format'
import { periodOf, useMonthChanged } from './months-data'
import { toast } from 'sonner'

/** Confirm sending a month: hours per project, an optional comment, and that the days lock until a decision. */
export function SendMonthDialog({ month, rowVersion, open, onClose }: { month: string; rowVersion: string | null; open: boolean; onClose: () => void }) {
  return (
    <FormDialog open={open} onClose={onClose} className="sm:max-w-xl">
      <SendMonthForm month={month} rowVersion={rowVersion} onClose={onClose} />
    </FormDialog>
  )
}

function SendMonthForm({ month, rowVersion, onClose }: { month: string; rowVersion: string | null; onClose: () => void }) {
  const report = useMyHours(periodOf(month))
  const send = useSendMonth()
  const changed = useMonthChanged()
  const [comment, setComment] = useState('')

  const byProject = new Map<string, { name: string; hours: number }>()
  for (const r of report.data?.rows ?? []) {
    const p = byProject.get(r.projectCode) ?? { name: r.projectName, hours: 0 }
    byProject.set(r.projectCode, { ...p, hours: p.hours + Number(r.hours.hours) })
  }
  const total = Number(report.data?.total.hours ?? 0)

  function submit() {
    send.mutate(
      { month, data: { rowVersion, comment: comment.trim() || null } },
      {
        onSuccess: () => {
          toast.success(`${monthName(month)} sent for approval.`)
          onClose()
        },
        onError: showError,
        // a refusal (e.g. the month changed in another tab) also reads the month again
        onSettled: () => void changed(),
      },
    )
  }

  return (
    <DialogForm
      title={`Send ${monthName(month)} for approval`}
      description="Your supervisor approves it or returns it with a comment. Until then the days of this month are read-only."
      submitLabel="Send month"
      canSubmit={!report.isPending}
      busy={send.isPending}
      onCancel={onClose}
      onSubmit={submit}
    >
      <ul className="divide-y rounded-md border">
        {[...byProject.entries()].map(([code, p]) => (
          <li key={code} className="flex justify-between px-3 py-2 text-sm">
            <span>
              <span className="font-mono text-xs text-muted-foreground">{code}</span> {p.name}
            </span>
            <span className="font-mono tabular-nums">{hours(p.hours)}</span>
          </li>
        ))}
        <li className="flex justify-between bg-secondary/60 px-3 py-2 text-sm font-medium">
          <span>Together</span>
          <span className="font-mono tabular-nums">{hours(total)}</span>
        </li>
      </ul>
      <Field label="Comment for your supervisor" htmlFor="send-comment" hint="Optional.">
        <Textarea id="send-comment" value={comment} onChange={(e) => setComment(e.target.value)} rows={2} />
      </Field>
      <p className="text-xs text-muted-foreground">The month covers all your projects at once. Empty days mean no work - there are no absences in Punchcard.</p>
    </DialogForm>
  )
}
