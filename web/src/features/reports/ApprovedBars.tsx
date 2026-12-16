import { useState } from 'react'
import type { AllProjectsRow } from '@/api/models'
import { hours } from '@/lib/format'

export const APPROVED = '#346aac'
export const NOT_YET = '#d6810c'

/**
 * Hours per project as stacked bars: approved (navy) and not yet approved (amber), with a 2px gap between them.
 * Projects with zero hours stay in the list - an empty bar is information too.
 */
export function ApprovedBars({ rows }: { rows: AllProjectsRow[] }) {
  const [hover, setHover] = useState<string | null>(null)
  const max = Math.max(...rows.map((r) => Number(r.hours.hours)), 1)
  return (
    <ul className="space-y-1.5">
      {rows.map((r) => {
        const total = Number(r.hours.hours)
        const approved = Number(r.hours.approved)
        const notYet = Number(r.hours.notApproved)
        return (
          <li
            key={r.projectCode}
            className="grid grid-cols-[13rem_1fr_4.5rem] items-center gap-3 text-sm"
            onMouseEnter={() => setHover(r.projectCode)}
            onMouseLeave={() => setHover(null)}
          >
            <span className="truncate" title={r.projectName}>
              <span className="font-mono text-xs text-muted-foreground">{r.projectCode}</span> {r.projectName}
            </span>
            <span className="relative flex h-4 items-center gap-0.5">
              {total === 0 && <span className="h-px w-full bg-border" />}
              {approved > 0 && <span className="h-full rounded-l-[4px] last:rounded-r-[4px]" style={{ width: `${(approved / max) * 100}%`, background: APPROVED }} />}
              {notYet > 0 && <span className="h-full rounded-r-[4px] first:rounded-l-[4px]" style={{ width: `${(notYet / max) * 100}%`, background: NOT_YET }} />}
              {hover === r.projectCode && total > 0 && (
                <span role="tooltip" className="absolute -top-9 left-0 z-10 rounded-md bg-popover px-2.5 py-1 text-xs whitespace-nowrap shadow-md ring-1 ring-border">
                  approved <b className="font-mono">{hours(approved)}</b> · not yet <b className="font-mono">{hours(notYet)}</b>
                </span>
              )}
            </span>
            <span className={`text-right font-mono text-[0.8125rem] tabular-nums ${total ? '' : 'text-muted-foreground'}`}>{hours(total)}</span>
          </li>
        )
      })}
    </ul>
  )
}
