import { cn } from 'cn'
import { useListMySignIns } from '@/api/endpoints/auth/auth'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { dayTime } from '@/lib/format'

const label: Record<string, string> = { signed_in: 'Signed in', wrong_password: 'Wrong password', locked: 'Locked', not_active: 'Not active' }

/** One's own last sign-in attempts (GET /api/my/sign-ins): a wrong password one did not type is worth noticing. */
export function SignInsCard() {
  const list = useListMySignIns({ PageSize: 15 })
  return (
    <Card>
      <CardHeader>
        <CardTitle>Your sign-ins</CardTitle>
        <CardDescription>Every attempt with your username. Something you did not do? Tell an owner.</CardDescription>
      </CardHeader>
      <CardContent>
        {list.isPending ? (
          <Skeleton className="h-24 w-full" />
        ) : (
          <ul className="space-y-1.5 text-sm" aria-label="Sign-in attempts">
            {(list.data?.content ?? []).map((s, i) => (
              <li key={i} className="flex items-center justify-between gap-3">
                <span className="font-mono text-xs">{dayTime(`${s.attemptedAt}Z`)}</span>
                <span className={cn('rounded-full px-2 py-0.5 text-xs font-medium', s.result === 'signed_in' ? 'bg-secondary ring-1 ring-border' : 'bg-deduction/12 text-deduction')}>
                  {label[s.result] ?? s.result}
                </span>
              </li>
            ))}
            {list.data?.content.length === 0 && <li className="text-muted-foreground">No sign-ins yet.</li>}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}
