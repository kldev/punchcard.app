import { useRef, useState, type KeyboardEvent } from 'react'
import { parseISO } from 'date-fns'
import { cn } from 'cn'
import { hm } from '@/lib/format'
import { CellNote } from './CellNote'
import { closedLabel, type CellView } from './cell'
import { SheetCell } from './SheetCell'

export interface SheetRow {
  code: string
  name: string
}

const weekday = (iso: string) => parseISO(iso).toLocaleDateString('en-GB', { weekday: 'short' })
const dayNo = (iso: string) => Number(iso.slice(8))
const isWeekend = (iso: string) => [0, 6].includes(parseISO(iso).getDay())

/**
 * A week (or a month) of projects and days, edited like a spreadsheet. It knows nothing about approval or roles:
 * it gets rows, days and a view of every cell, and reports what is typed. Read-only when [onType] is missing.
 * Keyboard: arrows and Tab move, Enter confirms and goes down, Escape cancels typing, Delete clears, Shift+Enter opens
 * the note of the cell ([onNote]; also the button in the cell's corner).
 */
export function HoursSheet({
  label,
  rows,
  days,
  cell,
  onType,
  onRevert,
  onNote,
  today,
  compact = false,
}: {
  label: string
  rows: SheetRow[]
  days: string[]
  cell: (code: string, day: string) => CellView
  onType?: (code: string, day: string, text: string) => void
  onRevert?: (code: string, day: string) => void
  /** A new note for a cell (the text, '' for none). */
  onNote?: (code: string, day: string, note: string) => void
  today: string
  compact?: boolean
}) {
  const dayTotal = (d: string) => rows.reduce((s, r) => s + cell(r.code, d).minutes, 0)
  const rowTotal = (code: string) => days.reduce((s, d) => s + cell(code, d).minutes, 0)
  const total = days.reduce((s, d) => s + dayTotal(d), 0)
  // the cell ("row-column") whose note is open
  const [noteAt, setNoteAt] = useState<string | null>(null)
  const table = useRef<HTMLTableElement>(null)
  const inputAt = (at: string) => table.current?.querySelector<HTMLElement>(`input[data-cell="${at}"]`) ?? null

  function move(event: KeyboardEvent<HTMLInputElement>, r: number, c: number) {
    const go = (dr: number, dc: number) => {
      event.preventDefault()
      const grid = event.currentTarget.closest('table')
      // skip closed cells: look further in the same direction
      for (let i = 1; i < 40; i++) {
        const next = grid?.querySelector<HTMLInputElement>(`input[data-cell="${r + dr * i}-${c + dc * i}"]`)
        if (next) return next.focus()
        if (r + dr * i < 0 || r + dr * i >= rows.length || c + dc * i < 0 || c + dc * i >= days.length) return
      }
    }
    if (event.key === 'Enter' && event.shiftKey) {
      event.preventDefault()
      if (onNote) setNoteAt(`${r}-${c}`)
    } else if (event.key === 'ArrowDown' || event.key === 'Enter') go(1, 0)
    else if (event.key === 'ArrowUp') go(-1, 0)
    else if (event.key === 'ArrowRight' && event.currentTarget.selectionStart === event.currentTarget.value.length) go(0, 1)
    else if (event.key === 'ArrowLeft' && event.currentTarget.selectionStart === 0) go(0, -1)
    else if (event.key === 'Escape') {
      event.preventDefault()
      onRevert?.(rows[r].code, days[c])
    }
  }

  return (
    <div className="overflow-x-auto rounded-lg border bg-card">
      <table ref={table} role="grid" aria-label={label} className={cn('w-full table-fixed border-collapse text-sm', compact ? 'min-w-[76rem]' : 'min-w-[44rem] sm:min-w-[56rem]')}>
        <colgroup>
          <col className={compact ? 'w-56' : 'w-36 sm:w-64'} />
          {days.map((d) => (
            <col key={d} />
          ))}
          <col className="w-20" />
        </colgroup>
        <thead>
          <tr className="bg-[color-mix(in_oklch,var(--primary)_7%,var(--card))]">
            <th scope="col" className={cn('sticky left-0 z-10 bg-inherit px-3 py-2 text-left font-mono text-[0.6875rem] font-normal tracking-[0.08em] text-primary/70 uppercase', compact ? 'min-w-52' : 'min-w-64')}>
              Project
            </th>
            {days.map((d) => (
              <th
                key={d}
                scope="col"
                className={cn('px-1 py-2 text-center font-normal', isWeekend(d) && 'text-muted-foreground', d === today && 'bg-signal/20', compact ? '' : '')}
              >
                {compact ? (
                  <span className="font-mono text-xs">{dayNo(d)}</span>
                ) : (
                  <>
                    <span className="block text-xs">{weekday(d)}</span>
                    <span className="font-mono text-[0.8125rem] font-medium">{dayNo(d)}</span>
                  </>
                )}
              </th>
            ))}
            <th scope="col" className="min-w-20 px-3 py-2 text-right font-mono text-[0.6875rem] font-normal tracking-[0.08em] text-primary/70 uppercase">
              {compact ? 'Month' : 'Week'}
            </th>
          </tr>
        </thead>
        <tbody>
          {rows.map((row, r) => (
            <tr key={row.code} className="border-t">
              <th scope="row" className="sticky left-0 z-10 truncate bg-card px-3 py-1.5 text-left font-normal" title={`${row.code} ${row.name}`}>
                <span className="font-mono text-xs text-muted-foreground">{row.code}</span> <span className="font-medium">{row.name}</span>
              </th>
              {days.map((d, c) => {
                const v = cell(row.code, d)
                const describe = [row.name, d, hm(v.minutes) || 'empty', v.closed ? closedLabel[v.closed] : v.state !== 'saved' ? v.state : '', v.problem ?? ''].filter(Boolean).join(', ')
                return (
                  <td
                    key={d}
                    title={v.closed ? closedLabel[v.closed] : (v.problem ?? v.note)}
                    className={cn(
                      'group relative border-l p-0 text-center',
                      v.closed && 'bg-[repeating-linear-gradient(135deg,transparent_0_5px,color-mix(in_oklch,var(--muted-foreground)_14%,transparent)_5px_6px)] text-muted-foreground',
                      d === today && !v.closed && 'bg-signal/5',
                    )}
                  >
                    <SheetCell
                      view={v}
                      describe={describe}
                      compact={compact}
                      cell={`${r}-${c}`}
                      onType={onType && ((text) => onType(row.code, d, text))}
                      onKeyDown={(e) => move(e, r, c)}
                    />
                    {onNote && (!v.closed || v.note) && (
                      <CellNote
                        open={noteAt === `${r}-${c}`}
                        onOpenChange={(open) => setNoteAt(open ? `${r}-${c}` : null)}
                        note={v.note}
                        minutes={v.minutes}
                        describe={describe}
                        back={() => inputAt(`${r}-${c}`)}
                        onSave={v.closed ? undefined : (note) => onNote(row.code, d, note)}
                      />
                    )}
                  </td>
                )
              })}
              <td className="border-l px-3 text-right font-mono text-[0.8125rem] font-medium tabular-nums">{hm(rowTotal(row.code))}</td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr className="border-t-2 border-primary/60 bg-[color-mix(in_oklch,var(--primary)_5%,var(--card))] font-medium">
            <th scope="row" className="sticky left-0 z-10 bg-inherit px-3 py-2 text-left">Together</th>
            {days.map((d) => {
              const t = dayTotal(d)
              return (
                <td key={d} className={cn('border-l text-center font-mono text-[0.8125rem] tabular-nums', t > 24 * 60 && 'text-deduction', t > 12 * 60 && t <= 24 * 60 && 'text-[#b86c06]')}>
                  {hm(t)}
                  {t > 12 * 60 && <span title={t > 24 * 60 ? 'More than 24 hours in a day' : 'More than 12 hours - the supervisor sees a mark'}> !</span>}
                </td>
              )
            })}
            <td className="border-l px-3 text-right font-mono text-[0.8125rem] font-semibold tabular-nums">{hm(total) || '0:00'}</td>
          </tr>
        </tfoot>
      </table>
    </div>
  )
}
