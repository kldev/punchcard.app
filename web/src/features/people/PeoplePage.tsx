import { useState } from 'react'
import { SearchIcon, UserPlusIcon } from 'lucide-react'
import { PageHeader } from '@/app/PageHeader'
import { useSession } from '@/app/useSession'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import { useDebounced } from '@/hooks/use-debounced'
import { useToday } from '@/hooks/use-today'
import { usePeople, type Person } from './people-data'
import { PeopleTable } from './PeopleTable'
import { PersonDialog } from './PersonDialog'
import { TemporaryPasswordDialog } from './TemporaryPasswordDialog'

/** People and accounts (owner, design 18-20): who works here, who approves whom, accounts with roles, locks and resets. */
export function PeoplePage() {
  const { me } = useSession()
  const today = useToday()
  const [now] = useState(() => Date.now())
  const [open, setOpen] = useState<Person | 'new' | null>(null)
  const [shown, setShown] = useState<{ username: string; password: string } | null>(null)
  const [search, setSearch] = useState('')
  const data = usePeople(useDebounced(search.trim()))
  const summary = data.summary
  // active owners; not read yet: as if this were the last one, the safe side for the "last owner" guard
  const owners = Number(summary?.activeOwners ?? 0)
  // the person open in the card, from the list read again after each change
  const current = open === 'new' || open === null ? open : (data.people.find((p) => p.employee.id === open.employee.id) ?? open)

  return (
    <div className="space-y-5">
      <PageHeader
        eyebrow="Company · owner"
        title="People and accounts"
        description={`${summary ? `${summary.people} people, ${summary.needAttention} need attention. ` : ''}An employee is the person in the company; an account is how they sign in.`}
        actions={
          <Button onClick={() => setOpen('new')}>
            <UserPlusIcon /> New employee
          </Button>
        }
      />
      <div className="relative max-w-xs">
        <SearchIcon className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground" />
        <Input aria-label="Search people" placeholder="Name or username" value={search} onChange={(e) => setSearch(e.target.value)} className="pl-8" />
      </div>
      {data.isPending ? (
        <Skeleton className="h-72 w-full rounded-lg" />
      ) : data.error ? (
        <div role="alert" className="rounded-lg border border-deduction/40 bg-deduction/5 p-4 text-sm">
          {data.error instanceof Error ? data.error.message : 'The people did not load.'}{' '}
          <Button variant="link" className="px-0" onClick={data.retry}>
            Try again
          </Button>
        </div>
      ) : (
        <PeopleTable people={data.people} meId={String(me.id)} today={today} now={now} onOpen={setOpen} />
      )}
      {data.hasMore && (
        <Button variant="outline" onClick={data.loadMore} disabled={data.loadingMore}>
          Load more
        </Button>
      )}
      <PersonDialog
        person={current}
        meId={String(me.id)}
        owners={owners}
        now={now}
        onClose={() => setOpen(null)}
        onPassword={setShown}
      />
      <TemporaryPasswordDialog shown={shown} onClose={() => setShown(null)} />
    </div>
  )
}
