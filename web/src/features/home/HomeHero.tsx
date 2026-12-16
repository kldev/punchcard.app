import { CalendarCheckIcon, TableIcon } from 'lucide-react'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { Button } from '@/components/ui/button'
import { day, weekOf } from '@/lib/format'

const greeting = (hour: number) => (hour < 12 ? 'Good morning' : hour < 18 ? 'Good afternoon' : 'Good evening')

/** Navy band at the top: who is signed in, today, one sentence of what matters, the two everyday actions. */
export function HomeHero({ username, today, hour, summary, records }: { username: string; today: string; hour: number; summary: string; records: boolean }) {
  return (
    <section className="relative overflow-hidden rounded-lg bg-sidebar p-6 text-sidebar-foreground sm:p-8">
      {/* punched-card corner: the same motif as the sign-in page, small */}
      <div aria-hidden className="absolute -top-2 left-[60%] hidden grid-cols-8 gap-2 opacity-70 xl:grid">
        {Array.from({ length: 32 }, (_, i) => (
          <span key={i} className={`h-4 w-2.5 rounded-[2px] ${(i * 7) % 5 === 0 ? 'bg-signal/80' : 'bg-white/[0.07]'}`} />
        ))}
      </div>
      <div className="relative flex flex-wrap items-center gap-5">
        <Avatar className="size-14">
          <AvatarFallback className="bg-signal font-heading text-lg font-semibold text-sidebar">{username.slice(0, 2).toUpperCase()}</AvatarFallback>
        </Avatar>
        <div className="min-w-0 flex-1 space-y-1">
          <p className="font-mono text-[0.6875rem] tracking-[0.18em] text-signal uppercase">
            Today · {day(today)} · week {weekOf(today)}
          </p>
          <h1 className="font-heading text-3xl font-semibold tracking-tight text-sidebar-accent-foreground sm:text-4xl">
            {greeting(hour)}, {username}
          </h1>
          <p className="max-w-2xl text-sm text-sidebar-foreground/75">{summary}</p>
        </div>
        {records && (
          <div className="flex flex-wrap gap-2">
            <Button render={<a href="/week" />} className="bg-signal text-sidebar hover:bg-signal/90">
              <TableIcon /> Open my week
            </Button>
            <Button
              render={<a href="/months" />}
              variant="outline"
              className="border-white/20 bg-transparent text-sidebar-accent-foreground hover:bg-white/10 hover:text-sidebar-accent-foreground"
            >
              <CalendarCheckIcon /> My months
            </Button>
          </div>
        )}
      </div>
    </section>
  )
}
