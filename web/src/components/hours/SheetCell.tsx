import type { KeyboardEvent } from 'react'
import { ArrowLeftRightIcon, CircleAlertIcon, LockIcon } from 'lucide-react'
import { cn } from 'cn'
import { hm } from '@/lib/format'
import type { CellView } from './cell'

/**
 * The inside of one cell of the sheet: an input, or the number when the cell is closed or the sheet is read-only, and
 * a sign for every state besides its colour.
 */
export function SheetCell({
  view: v,
  describe,
  compact,
  cell,
  onType,
  onKeyDown,
}: {
  view: CellView
  describe: string
  compact: boolean
  /** "row-column", for moving between inputs with the keyboard. */
  cell: string
  onType?: (text: string) => void
  onKeyDown: (event: KeyboardEvent<HTMLInputElement>) => void
}) {
  return (
    <>
      {v.closed || !onType ? (
        <span aria-label={describe} className={cn('flex h-9 items-center justify-center font-mono text-[0.8125rem] tabular-nums', compact && 'h-8 text-xs')}>
          {v.closed === 'month sent' || v.closed === 'month approved' ? hm(v.minutes) || <LockIcon className="size-3 opacity-40" /> : hm(v.minutes)}
        </span>
      ) : (
        <input
          data-cell={cell}
          aria-label={describe}
          aria-invalid={v.state === 'problem' || undefined}
          inputMode="decimal"
          size={1}
          value={v.text ?? hm(v.minutes)}
          onChange={(e) => onType(e.target.value)}
          onFocus={(e) => e.target.select()}
          onKeyDown={onKeyDown}
          className={cn(
            'h-9 w-full bg-transparent text-center font-mono text-[0.8125rem] tabular-nums outline-none focus:bg-card',
            (v.state === 'saved' || v.state === 'changed') && 'focus:ring-2 focus:ring-ring focus:ring-inset',
            v.state === 'changed' && 'bg-signal/25',
            v.state === 'problem' && 'bg-deduction/8 ring-2 ring-deduction ring-inset',
            v.state === 'conflict' && 'bg-[#d6810c]/10 ring-2 ring-[#d6810c] ring-inset',
          )}
        />
      )}
      {v.state === 'changed' && <span aria-hidden className="pointer-events-none absolute top-1 right-1 size-1.5 rounded-full bg-[#d6810c]" />}
      {v.state === 'problem' && <CircleAlertIcon aria-hidden className="pointer-events-none absolute top-0.5 right-0.5 size-3 text-deduction" />}
      {v.state === 'conflict' && <ArrowLeftRightIcon aria-hidden className="pointer-events-none absolute top-0.5 right-0.5 size-3 text-[#b86c06]" />}
      {v.note && <span aria-hidden className="pointer-events-none absolute bottom-0 left-0 size-2 bg-primary/60 [clip-path:polygon(0_0,0_100%,100%_100%)]" />}
      {v.changedFrom !== undefined && <span aria-hidden className="pointer-events-none absolute inset-0.5 rounded-sm ring-2 ring-[#d6810c]" />}
    </>
  )
}
