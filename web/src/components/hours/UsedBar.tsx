import { cn } from 'cn'

/** Used part of the planned hours; above 90% the bar turns red. "not set" when the project has no plan. */
export function UsedBar({ used }: { used: number | null }) {
  if (used === null) return <span className="text-xs text-muted-foreground">no plan</span>
  return (
    <div className="flex items-center gap-2">
      <div className="h-1.5 flex-1 overflow-hidden rounded-full bg-secondary">
        <div className={cn('h-full rounded-full', used > 0.9 ? 'bg-deduction' : 'bg-primary')} style={{ width: `${Math.min(used, 1) * 100}%` }} />
      </div>
      <span className="w-9 text-right font-mono text-xs tabular-nums">{Math.round(used * 100)}%</span>
    </div>
  )
}
