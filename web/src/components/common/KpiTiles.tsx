import { cn } from 'cn'

export interface Kpi {
  label: string
  value: string
  hint: string
  /** "good" / "bad" colour the value; none = neutral. */
  tone?: 'good' | 'bad'
}

/** Row of headline numbers: label in mono, value large, one line explaining where it comes from. */
export function KpiTiles({ items }: { items: Kpi[] }) {
  return (
    <dl className={cn('grid grid-cols-2 gap-px overflow-hidden rounded-md border bg-border md:grid-cols-3', items.length > 3 && 'xl:grid-cols-6')}>
      {items.map((k) => (
        <div key={k.label} className="bg-card px-4 py-3.5">
          <dt className="font-mono text-[0.6875rem] tracking-[0.08em] text-primary/70 uppercase">{k.label}</dt>
          <dd className={cn('mt-1 font-heading text-3xl font-semibold tracking-tight tabular-nums', k.tone === 'bad' && 'text-deduction', k.tone === 'good' && 'text-bonus')}>{k.value}</dd>
          <dd className="text-xs text-muted-foreground">{k.hint}</dd>
        </div>
      ))}
    </dl>
  )
}
