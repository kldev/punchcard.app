import { useState } from 'react'
import { StickyNoteIcon } from 'lucide-react'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'
import { Popover, PopoverContent, PopoverDescription, PopoverTitle, PopoverTrigger } from '@/components/ui/popover'
import { Textarea } from '@/components/ui/textarea'

/** At most this many characters (51003). */
export const noteMax = 500

/**
 * The note of one cell, in a popover: opened by Shift+Enter in the cell or by the small button in its corner. Done
 * keeps the text as a change of the sheet (saved with Save, taken back with Undo); Escape and Cancel change nothing;
 * either way the focus goes back to the cell ([back]). A note belongs to hours: the API deletes a cell of 0 hours with
 * its note, so without hours the field waits for them. [onSave] missing: the note is only read (a closed cell).
 */
export function CellNote({
  open,
  onOpenChange,
  note,
  minutes,
  describe,
  back,
  onSave,
}: {
  open: boolean
  onOpenChange: (open: boolean) => void
  note: string | undefined
  minutes: number
  describe: string
  back: () => HTMLElement | null
  onSave?: (note: string) => void
}) {
  const [text, setText] = useState(note ?? '')
  const editable = Boolean(onSave) && minutes > 0

  return (
    <Popover
      open={open}
      onOpenChange={(next) => {
        if (next) setText(note ?? '') // every opening starts from the cell's note
        onOpenChange(next)
      }}
    >
      <PopoverTrigger
        aria-label={`Note: ${describe}`}
        tabIndex={-1}
        className={cn(
          'absolute top-0 left-0 grid size-4 place-items-center rounded-br-sm text-primary/70 opacity-0 outline-none group-focus-within:opacity-100 group-hover:opacity-100 hover:bg-primary/10',
          open && 'opacity-100',
        )}
      >
        <StickyNoteIcon className="size-2.5" />
      </PopoverTrigger>
      <PopoverContent align="start" finalFocus={() => back()} className="w-80">
        <PopoverTitle>Note</PopoverTitle>
        <PopoverDescription>
          {!onSave
            ? 'Only read: the cell is closed.'
            : minutes > 0
              ? 'What was done. Saved with the hours, by Save.'
              : 'Type the hours first: a cell without hours keeps no note.'}
        </PopoverDescription>
        <Textarea
          aria-label="Note"
          value={text}
          maxLength={noteMax}
          readOnly={!editable}
          disabled={Boolean(onSave) && minutes === 0}
          onChange={(e) => setText(e.target.value)}
          rows={3}
        />
        {editable && (
          <div className="flex items-center justify-between gap-2">
            <span className="font-mono text-xs text-muted-foreground">
              {text.length}/{noteMax}
            </span>
            <span className="flex gap-2">
              <Button variant="ghost" size="sm" onClick={() => onOpenChange(false)}>
                Cancel
              </Button>
              <Button
                size="sm"
                onClick={() => {
                  onSave?.(text.trim())
                  onOpenChange(false)
                }}
              >
                Done
              </Button>
            </span>
          </div>
        )}
      </PopoverContent>
    </Popover>
  )
}
