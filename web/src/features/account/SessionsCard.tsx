import { useQueryClient } from '@tanstack/react-query'
import { LaptopIcon, LogOutIcon, SmartphoneIcon } from 'lucide-react'
import { toast } from 'sonner'
import { getListMySessionsQueryKey, useEndMySession, useListMySessions } from '@/api/endpoints/auth/auth'
import { useSession } from '@/app/useSession'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { showError } from '@/lib/errors'
import { dayTime } from '@/lib/format'
import { deviceOf } from './user-agent'

/** Where the person is signed in, each with Sign out but this one (GET and DELETE /api/my/sessions). */
export function SessionsCard() {
  const { me } = useSession()
  const client = useQueryClient()
  const list = useListMySessions()
  const end = useEndMySession()

  function signOut(id: number | string, name: string) {
    end.mutate(
      { id: Number(id) },
      {
        onSuccess: () => toast.success(`${name} signed out.`),
        onError: showError,
        onSettled: () => void client.invalidateQueries({ queryKey: getListMySessionsQueryKey() }),
      },
    )
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Sessions</CardTitle>
        <CardDescription>Where you are signed in. A session ends after some time without use.</CardDescription>
      </CardHeader>
      <CardContent>
        {list.isPending ? (
          <Skeleton className="h-24 w-full" />
        ) : (
          <ul className="divide-y">
            {(list.data ?? []).map((s) => {
              const device = deviceOf(s.userAgent)
              const Icon = device.phone ? SmartphoneIcon : LaptopIcon
              return (
                <li key={String(s.id)} className="flex items-center gap-3 py-2.5">
                  <Icon className="size-5 shrink-0 text-primary" />
                  <div className="min-w-0 flex-1 text-sm">
                    <p className="font-medium">
                      {device.name} {s.current && <span className="ml-1 rounded-full bg-signal/25 px-1.5 py-0.5 text-xs font-normal">this browser</span>}
                    </p>
                    <p className="font-mono text-xs text-muted-foreground">
                      {s.ipAddress ?? 'no address'} · since {dayTime(`${s.startedAt}Z`)}
                    </p>
                  </div>
                  {!s.current && !me.actedBy && (
                    <Button size="sm" variant="ghost" disabled={end.isPending} onClick={() => signOut(s.id, device.name)} aria-label={`Sign out ${device.name}`}>
                      <LogOutIcon /> Sign out
                    </Button>
                  )}
                </li>
              )
            })}
            {list.data?.length === 0 && <li className="py-4 text-sm text-muted-foreground">No open session of this account - you act as it from yours.</li>}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}
