import type { ReactNode } from 'react'

/** Page title on paper: amber line + mono eyebrow, heading font title, one sentence, actions on the right. */
export function PageHeader({ eyebrow, title, description, actions }: { eyebrow: string; title: string; description: string; actions?: ReactNode }) {
  return (
    <div className="flex flex-wrap items-end justify-between gap-4">
      <div className="space-y-2">
        <p className="flex items-center gap-2 font-mono text-[0.6875rem] tracking-[0.18em] text-primary/70 uppercase">
          <span aria-hidden className="h-0.5 w-6 bg-signal" />
          {eyebrow}
        </p>
        <h1 className="font-heading text-3xl leading-[1.05] font-semibold tracking-tight sm:text-4xl">{title}</h1>
        <p className="max-w-2xl text-sm text-muted-foreground">{description}</p>
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  )
}
