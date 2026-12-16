import type { ReactNode } from 'react'
import { Logo } from '@/app/Logo'

// A punched card as the background motif: rows of holes, some punched (amber), drawn with CSS only.
const holes = Array.from({ length: 12 * 22 }, (_, i) => ((i * 7919) % 13 < 3 ? 'bg-signal/80' : (i * 31) % 11 < 1 ? 'bg-signal/30' : 'bg-white/[0.06]'))

/** Sign-in and first-password pages: navy card panel with the motif on the left, the form on paper on the right. */
export function AuthLayout({ children }: { children: ReactNode }) {
  return (
    <div className="grid min-h-svh lg:grid-cols-[minmax(0,1.1fr)_minmax(0,1fr)]">
      <aside className="relative hidden overflow-hidden bg-sidebar p-12 text-sidebar-foreground lg:flex lg:flex-col lg:justify-between">
        <div aria-hidden className="absolute inset-0 grid grid-cols-[repeat(22,1fr)] gap-3 p-10 opacity-90 [mask-image:linear-gradient(to_bottom,black,black_30%,transparent_58%)]">
          {holes.map((c, i) => (
            <span key={i} className={`h-6 rounded-[3px] ${c}`} />
          ))}
        </div>
        <div className="relative flex items-center gap-3">
          <span className="grid size-10 place-items-center rounded-md bg-signal">
            <Logo className="size-6 text-sidebar" />
          </span>
          <span className="font-heading text-2xl font-semibold tracking-tight text-sidebar-accent-foreground">Punchcard</span>
        </div>
        <div className="relative mt-auto max-w-md space-y-3 pb-10">
          <p className="font-heading text-4xl leading-tight font-semibold tracking-tight text-sidebar-accent-foreground">Hours on projects, recorded once and counted right.</p>
          <p className="text-sidebar-foreground/70">Type your week like a spreadsheet, send the month, and your supervisor approves it. Reports always match the sheets.</p>
        </div>
        <p className="relative font-mono text-xs tracking-[0.14em] text-sidebar-foreground/50 uppercase">One company · one installation</p>
      </aside>
      <main className="flex items-center justify-center p-6 sm:p-12">
        <div className="w-full max-w-sm space-y-6">{children}</div>
      </main>
    </div>
  )
}
