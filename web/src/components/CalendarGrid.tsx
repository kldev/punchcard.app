import type { KeyboardEvent, RefObject } from 'react'
import {
  addDays,
  addMonths,
  eachDayOfInterval,
  endOfMonth,
  endOfWeek,
  format,
  isSameDay,
  isSameMonth,
  isToday,
  startOfMonth,
  startOfWeek,
} from 'date-fns'
import { enGB } from 'date-fns/locale'
import { ChevronLeftIcon, ChevronRightIcon } from 'lucide-react'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'
import { day, toIsoDate } from '@/lib/format'

const week = { weekStartsOn: 1 } as const // weeks start on Monday (ISO 8601)
const weekdays = ['Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa', 'Su']

/** Weeks of the month view: whole weeks from Monday, 4-6 rows of 7 days. */
function monthWeeks(month: Date): Date[][] {
  const days = eachDayOfInterval({ start: startOfWeek(startOfMonth(month), week), end: endOfWeek(endOfMonth(month), week) })
  return Array.from({ length: days.length / 7 }, (_, row) => days.slice(row * 7, row * 7 + 7))
}

/** Grid keys: day, week, month, start and end of the week. */
const steps: Record<string, (from: Date) => Date> = {
  ArrowLeft: (d) => addDays(d, -1),
  ArrowRight: (d) => addDays(d, 1),
  ArrowUp: (d) => addDays(d, -7),
  ArrowDown: (d) => addDays(d, 7),
  PageUp: (d) => addMonths(d, -1),
  PageDown: (d) => addMonths(d, 1),
  Home: (d) => startOfWeek(d, week),
  End: (d) => endOfWeek(d, week),
}

/**
 * Month grid with navigation: [focused] is the day with focus and decides the month shown.
 * Keyboard: arrows (day/week), PageUp/PageDown (month), Home/End (week), Enter/Space picks.
 */
export function CalendarGrid({
  focused,
  onFocusChange,
  selected,
  onPick,
  isDisabled,
  disabledHint,
  gridRef,
}: {
  focused: Date
  onFocusChange: (date: Date) => void
  selected?: Date
  onPick: (date: Date) => void
  isDisabled: (date: Date) => boolean
  disabledHint?: string
  gridRef: RefObject<HTMLDivElement | null>
}) {
  const title = format(focused, 'LLLL yyyy', { locale: enGB })

  function onKeyDown(event: KeyboardEvent) {
    const step = steps[event.key]
    if (!step) return
    event.preventDefault()
    const next = step(focused)
    onFocusChange(next)
    // after render (maybe of a new month) focus goes to the day button
    requestAnimationFrame(() => gridRef.current?.querySelector<HTMLButtonElement>(`[data-day="${toIsoDate(next)}"]`)?.focus())
  }

  return (
    <>
      <div className="flex items-center justify-between">
        <Button variant="ghost" size="icon-sm" aria-label="Previous month" onClick={() => onFocusChange(addMonths(focused, -1))}>
          <ChevronLeftIcon />
        </Button>
        <span className="font-heading text-sm font-semibold capitalize" aria-live="polite">
          {title}
        </span>
        <Button variant="ghost" size="icon-sm" aria-label="Next month" onClick={() => onFocusChange(addMonths(focused, 1))}>
          <ChevronRightIcon />
        </Button>
      </div>

      <div ref={gridRef} role="grid" aria-label={title} onKeyDown={onKeyDown}>
        <div role="row" className="grid grid-cols-7">
          {weekdays.map((name, index) => (
            <span
              key={name}
              role="columnheader"
              className={cn('flex h-8 items-center justify-center text-xs font-medium text-muted-foreground', index >= 5 && 'text-muted-foreground/60')}
            >
              {name}
            </span>
          ))}
        </div>
        {monthWeeks(focused).map((days) => (
          <div key={toIsoDate(days[0])} role="row" className="grid grid-cols-7 gap-0.5">
            {days.map((date) => (
              <DayButton
                key={toIsoDate(date)}
                date={date}
                outside={!isSameMonth(date, focused)}
                focused={isSameDay(date, focused)}
                selected={selected !== undefined && isSameDay(date, selected)}
                disabled={isDisabled(date)}
                disabledHint={disabledHint}
                onPick={onPick}
                onFocus={onFocusChange}
              />
            ))}
          </div>
        ))}
      </div>
    </>
  )
}

function DayButton({
  date,
  outside,
  focused,
  selected,
  disabled,
  disabledHint,
  onPick,
  onFocus,
}: {
  date: Date
  outside: boolean
  focused: boolean
  selected: boolean
  disabled: boolean
  disabledHint?: string
  onPick: (date: Date) => void
  onFocus: (date: Date) => void
}) {
  const iso = toIsoDate(date)
  const weekend = date.getDay() === 0 || date.getDay() === 6
  return (
    <button
      type="button"
      role="gridcell"
      data-day={iso}
      tabIndex={focused ? 0 : -1}
      aria-selected={selected}
      aria-disabled={disabled}
      aria-label={`${day(iso)}${disabled && disabledHint ? ` - ${disabledHint}` : ''}`}
      onClick={() => !disabled && onPick(date)}
      onFocus={() => onFocus(date)}
      className={cn(
        'relative flex size-9 items-center justify-center rounded-md text-sm tabular-nums transition-colors outline-none',
        'focus-visible:ring-3 focus-visible:ring-ring/50',
        weekend && 'text-muted-foreground',
        outside && 'text-muted-foreground/50',
        !selected && !disabled && 'hover:bg-accent',
        isToday(date) && !selected && 'font-semibold text-primary after:absolute after:bottom-1 after:size-1 after:rounded-full after:bg-signal',
        selected && 'bg-primary font-semibold text-primary-foreground',
        disabled && 'cursor-not-allowed text-muted-foreground/40 line-through decoration-muted-foreground/40',
      )}
    >
      {format(date, 'd')}
    </button>
  )
}
