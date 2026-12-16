import type { KeyboardEvent, ReactNode } from 'react'
import { cn } from 'cn'
import { TableCell, TableHead, TableRow } from '@/components/ui/table'

/** Header of a number column: right-aligned. */
export function NumHead({ className, children, title }: { className?: string; children?: ReactNode; title?: string }) {
  return (
    <TableHead className={cn('text-right', className)} title={title}>
      {children}
    </TableHead>
  )
}

/** Number cell: right-aligned, tabular digits so columns line up. */
export function NumCell({ className, children }: { className?: string; children: ReactNode }) {
  return <TableCell className={cn('text-right font-mono text-[0.8125rem] tabular-nums', className)}>{children}</TableCell>
}

/** "No data" row across the whole table. */
export function EmptyRow({ colSpan, children }: { colSpan: number; children: ReactNode }) {
  return (
    <TableRow>
      <TableCell colSpan={colSpan} className="py-6 text-center whitespace-normal text-muted-foreground">
        {children}
      </TableCell>
    </TableRow>
  )
}

/**
 * Clickable row (select, open): works from the keyboard too - Tab to the row, Enter or Space.
 * [selected] highlights the row (data-state as in shadcn).
 */
export function SelectableRow({
  selected = false,
  onSelect,
  label,
  className,
  children,
}: {
  selected?: boolean
  onSelect: () => void
  label?: string
  className?: string
  children: ReactNode
}) {
  function onKeyDown(event: KeyboardEvent) {
    if (event.target !== event.currentTarget) return // buttons inside the row handle their own keys
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault()
      onSelect()
    }
  }

  return (
    <TableRow
      tabIndex={0}
      aria-selected={selected}
      aria-label={label}
      data-state={selected ? 'selected' : undefined}
      onClick={onSelect}
      onKeyDown={onKeyDown}
      className={cn('cursor-pointer outline-none focus-visible:bg-accent focus-visible:shadow-[inset_0_0_0_2px_var(--ring)]', className)}
    >
      {children}
    </TableRow>
  )
}
