import { CheckIcon, CircleIcon } from 'lucide-react'
import { cn } from 'cn'

/** The rules as a list that ticks while typing, so the reason for a refusal is known before sending. */
export function PasswordChecklist({ items }: { items: { ok: boolean; text: string }[] }) {
  return (
    <ul className="space-y-1 text-sm" aria-live="polite">
      {items.map((i) => (
        <li key={i.text} className={cn('flex items-center gap-2', i.ok ? 'text-bonus' : 'text-muted-foreground')}>
          {i.ok ? <CheckIcon className="size-4" /> : <CircleIcon className="size-3.5" />} {i.text}
        </li>
      ))}
    </ul>
  )
}
