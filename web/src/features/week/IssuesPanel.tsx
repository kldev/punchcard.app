import { ArrowLeftRightIcon, CircleAlertIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { hmZero, shortDay } from '@/lib/format'

/** Problems and conflicts of the last typing or save, each on its cell; conflicts show both numbers to choose from. */
export function IssuesPanel({
  problems,
  conflicts,
  names,
  onResolve,
}: {
  problems: { key: string; text: string }[]
  conflicts: { key: string; theirs: number; mine: number }[]
  /** Project names by code. */
  names: Map<string, string>
  onResolve: (key: string, keep: 'mine' | 'theirs') => void
}) {
  if (!problems.length && !conflicts.length) return null
  const where = (key: string) => {
    const [code, day] = key.split('|')
    return `${code} ${names.get(code) ?? ''} · ${shortDay(day)}`
  }
  return (
    <div className="grid gap-3 lg:grid-cols-2">
      {problems.map((p) => (
        <div key={p.key} role="alert" className="flex gap-3 rounded-lg border border-deduction/40 bg-deduction/5 p-3">
          <CircleAlertIcon className="mt-0.5 size-4 shrink-0 text-deduction" />
          <div>
            <p className="text-sm font-medium">{where(p.key)}</p>
            <p className="text-sm text-muted-foreground">{p.text}</p>
          </div>
        </div>
      ))}
      {conflicts.map((c) => (
        <div key={c.key} role="alert" className="flex gap-3 rounded-lg border border-[#d6810c]/60 bg-[#d6810c]/8 p-3">
          <ArrowLeftRightIcon className="mt-0.5 size-4 shrink-0 text-[#b86c06]" />
          <div className="flex-1 space-y-2">
            <div>
              <p className="text-sm font-medium">{where(c.key)} was changed elsewhere</p>
              <p className="text-sm text-muted-foreground">Nothing was overwritten. Pick the number to keep, then save again.</p>
            </div>
            <div className="flex flex-wrap gap-2">
              <Button size="sm" variant="outline" onClick={() => onResolve(c.key, 'mine')}>
                Keep mine <span className="font-mono">{hmZero(c.mine)}</span>
              </Button>
              <Button size="sm" variant="outline" onClick={() => onResolve(c.key, 'theirs')}>
                Take saved <span className="font-mono">{hmZero(c.theirs)}</span>
              </Button>
            </div>
          </div>
        </div>
      ))}
    </div>
  )
}
