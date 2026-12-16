/** Eyebrow with the amber line, title and one sentence: the top of the sign-in and password pages. */
export function AuthHeading({ eyebrow, title, description }: { eyebrow: string; title: string; description: string }) {
  return (
    <div className="space-y-2">
      <p className="flex items-center gap-2 font-mono text-[0.6875rem] tracking-[0.18em] text-primary/70 uppercase">
        <span aria-hidden className="h-0.5 w-6 bg-signal" /> {eyebrow}
      </p>
      <h1 className="font-heading text-3xl font-semibold tracking-tight">{title}</h1>
      <p className="text-sm text-muted-foreground">{description}</p>
    </div>
  )
}
