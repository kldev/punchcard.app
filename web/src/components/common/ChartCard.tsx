import { useState, type ReactNode } from 'react'
import { cn } from 'cn'
import { Card, CardAction, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

/** Card with a chart and the same data as a table (switch in the corner), legend under the title. */
export function ChartCard({
  title,
  description,
  legend,
  chart,
  table,
  className,
}: {
  title: string
  description: string
  legend?: { label: string; color: string }[]
  chart: ReactNode
  table: ReactNode
  className?: string
}) {
  const [view, setView] = useState<'chart' | 'table'>('chart')

  return (
    <Card className={className}>
      <CardHeader>
        <CardTitle>{title}</CardTitle>
        <CardDescription>{description}</CardDescription>
        <CardAction>
          <div role="group" aria-label="View" className="flex rounded-md border bg-secondary/60 p-0.5 text-xs">
            {(['chart', 'table'] as const).map((v) => (
              <button
                key={v}
                type="button"
                aria-pressed={view === v}
                onClick={() => setView(v)}
                className={cn('rounded-sm px-2 py-1 outline-none focus-visible:ring-2 focus-visible:ring-ring', view === v ? 'bg-card font-medium shadow-[0_0_0_1px_var(--border)]' : 'text-muted-foreground')}
              >
                {v === 'chart' ? 'Chart' : 'Table'}
              </button>
            ))}
          </div>
        </CardAction>
        {legend && view === 'chart' && (
          <ul className="col-span-full mt-1 flex flex-wrap gap-x-4 gap-y-1 text-xs text-muted-foreground">
            {legend.map((l) => (
              <li key={l.label} className="flex items-center gap-1.5">
                <span className="size-2.5 rounded-[2px]" style={{ background: l.color }} />
                {l.label}
              </li>
            ))}
          </ul>
        )}
      </CardHeader>
      <CardContent>{view === 'chart' ? chart : table}</CardContent>
    </Card>
  )
}
