import { useState } from 'react'
import { CheckIcon, CornerUpLeftIcon, RotateCcwIcon, SendIcon, Undo2Icon, type LucideIcon } from 'lucide-react'
import { cn } from 'cn'
import type { GetMyMonthComment } from '@/api/models'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { Button } from '@/components/ui/button'
import { Textarea } from '@/components/ui/textarea'
import { dayTime } from '@/lib/format'

/** The action a comment came with (MonthAction in src/Punchcard.Api/Common/Months.cs), as a word and an icon. */
const actions: Record<string, { label: string; icon: LucideIcon; className: string }> = {
  send: { label: 'sent', icon: SendIcon, className: 'text-primary' },
  take_back: { label: 'took back', icon: Undo2Icon, className: 'text-muted-foreground' },
  approve: { label: 'approved', icon: CheckIcon, className: 'text-bonus' },
  return: { label: 'returned', icon: CornerUpLeftIcon, className: 'text-deduction' },
  reopen: { label: 'reopened', icon: RotateCcwIcon, className: 'text-deduction' },
}

/**
 * The comments of one month, oldest first; one with an action is marked. Optional box to add one: onAdd resolves true
 * when the comment was saved, and only then the box empties.
 */
export function Conversation({
  items,
  meId,
  onAdd,
  busy = false,
}: {
  items: GetMyMonthComment[]
  meId: number | string
  onAdd?: (text: string) => Promise<boolean>
  busy?: boolean
}) {
  const [text, setText] = useState('')
  return (
    <div className="space-y-3">
      {items.length === 0 && <p className="text-sm text-muted-foreground">No comments yet.</p>}
      <ol className="space-y-3">
        {items.map((c, i) => {
          const mine = String(c.authorAccountId) === String(meId)
          const action = c.action ? actions[c.action] : undefined
          return (
            <li key={`${c.createdAt}-${i}`} className={cn('flex gap-2.5', mine && 'flex-row-reverse')}>
              <Avatar className="size-7">
                <AvatarFallback className={cn('text-[0.625rem]', mine ? 'bg-primary text-primary-foreground' : 'bg-secondary')}>
                  {c.authorName.slice(0, 2).toUpperCase()}
                </AvatarFallback>
              </Avatar>
              <div className={cn('max-w-[80%] rounded-lg px-3 py-2 ring-1 ring-border', mine ? 'bg-primary/5' : 'bg-card')}>
                <p className="flex flex-wrap items-center gap-1.5 text-xs text-muted-foreground">
                  <span className="font-medium text-foreground">{c.authorName}</span> · {dayTime(c.createdAt)}
                  {action && (
                    <span className={cn('inline-flex items-center gap-0.5 font-medium', action.className)}>
                      <action.icon className="size-3" /> {action.label}
                    </span>
                  )}
                </p>
                <p className="text-sm whitespace-pre-line">{c.content}</p>
              </div>
            </li>
          )
        })}
      </ol>
      {onAdd && (
        <form
          className="flex items-end gap-2"
          onSubmit={(event) => {
            event.preventDefault()
            void onAdd(text.trim()).then((saved) => saved && setText(''))
          }}
        >
          <Textarea aria-label="Comment" value={text} onChange={(e) => setText(e.target.value)} placeholder="Write a comment" rows={2} className="min-h-0" />
          <Button type="submit" variant="outline" disabled={!text.trim() || busy}>
            Add
          </Button>
        </form>
      )}
    </div>
  )
}
