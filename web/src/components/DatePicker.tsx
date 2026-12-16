import { useRef, useState } from 'react'
import { parseISO } from 'date-fns'
import { CalendarIcon, ChevronDownIcon } from 'lucide-react'
import { cn } from 'cn'
import { CalendarGrid } from '@/components/CalendarGrid'
import { Button } from '@/components/ui/button'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { day, toIsoDate } from '@/lib/format'

/**
 * Day picker: a button with the date and a month calendar in a Popover (shadcn + date-fns, no calendar library).
 * The value is text "2026-11-16" as in the API ('' = none). [isDisabled] blocks days, [disabledHint] says why,
 * [clearLabel] adds a clear button (optional field, e.g. "Open end").
 */
export function DatePicker({
  id,
  value,
  onChange,
  isDisabled,
  disabledHint,
  placeholder = 'Pick a day',
  clearLabel,
}: {
  id?: string
  value: string
  onChange: (iso: string) => void
  isDisabled?: (date: Date) => boolean
  disabledHint?: string
  placeholder?: string
  clearLabel?: string
}) {
  const selected = value ? parseISO(value) : undefined
  const [open, setOpen] = useState(false)
  const [today] = useState(() => new Date()) // fixed for the life of the component (no new Date() in render)
  const [focused, setFocused] = useState<Date>(() => selected ?? today)
  const grid = useRef<HTMLDivElement>(null)
  const blocked = (date: Date) => isDisabled?.(date) ?? false

  const choose = (iso: string) => {
    onChange(iso)
    setOpen(false)
  }

  return (
    <Popover
      open={open}
      onOpenChange={(next) => {
        if (next) setFocused(selected ?? today) // opens on the picked day or on today
        setOpen(next)
      }}
    >
      <PopoverTrigger
        render={<Button id={id} variant="outline" className={cn('h-9 w-full justify-between px-3 font-normal', !selected && 'text-muted-foreground')} />}
      >
        <span className="flex items-center gap-2">
          <CalendarIcon className="text-muted-foreground" />
          {value ? day(value) : placeholder}
        </span>
        <ChevronDownIcon className="text-muted-foreground" />
      </PopoverTrigger>

      <PopoverContent
        align="start"
        className="w-auto gap-2 p-3"
        initialFocus={() => grid.current?.querySelector<HTMLButtonElement>('[tabindex="0"]') ?? true}
      >
        <CalendarGrid
          focused={focused}
          onFocusChange={setFocused}
          selected={selected}
          onPick={(date) => choose(toIsoDate(date))}
          isDisabled={blocked}
          disabledHint={disabledHint}
          gridRef={grid}
        />
        <div className="flex items-center justify-between gap-3 border-t pt-2 text-xs text-muted-foreground">
          <span className="max-w-48">{disabledHint}</span>
          <span className="flex items-center gap-1">
            {clearLabel && (
              <Button variant="ghost" size="xs" onClick={() => choose('')}>
                {clearLabel}
              </Button>
            )}
            <Button variant="ghost" size="xs" disabled={blocked(today)} onClick={() => choose(toIsoDate(today))}>
              Today
            </Button>
          </span>
        </div>
      </PopoverContent>
    </Popover>
  )
}
