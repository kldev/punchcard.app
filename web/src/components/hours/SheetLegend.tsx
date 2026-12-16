import { ArrowLeftRightIcon, CircleAlertIcon } from 'lucide-react'

/** What the cell looks mean; every state has a sign as well as a colour. */
export function SheetLegend() {
  const item = 'flex items-center gap-1.5'
  const swatch = 'relative inline-block h-4 w-6 rounded-sm border'
  return (
    <ul className="flex flex-wrap gap-x-5 gap-y-1.5 text-xs text-muted-foreground">
      <li className={item}>
        <span className={`${swatch} bg-signal/25`}>
          <span className="absolute top-0.5 right-0.5 size-1 rounded-full bg-[#d6810c]" />
        </span>
        changed, not saved
      </li>
      <li className={item}>
        <span className={`${swatch} ring-2 ring-deduction ring-inset`} />
        <CircleAlertIcon className="size-3 text-deduction" /> problem
      </li>
      <li className={item}>
        <span className={`${swatch} ring-2 ring-[#d6810c] ring-inset`} />
        <ArrowLeftRightIcon className="size-3 text-[#b86c06]" /> changed elsewhere
      </li>
      <li className={item}>
        <span className={`${swatch} bg-[repeating-linear-gradient(135deg,transparent_0_3px,color-mix(in_oklch,var(--muted-foreground)_25%,transparent)_3px_4px)]`} />
        closed: outside the assignment, future or sent month
      </li>
      <li className={item}>
        <span className={`${swatch} overflow-hidden`}>
          <span className="absolute bottom-0 left-0 size-2 bg-primary/60 [clip-path:polygon(0_0,0_100%,100%_100%)]" />
        </span>
        has a note
      </li>
      <li className="font-mono">Keys: arrows · Enter · Esc · Delete · Shift+Enter note · Ctrl+S · Ctrl+Z · PgUp/PgDn</li>
    </ul>
  )
}
