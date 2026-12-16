import { useEffect, useMemo, type ReactNode } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { getMeQueryKey, useMe } from '@/api/endpoints/auth/auth'
import type { MeResponse } from '@/api/models'
import { ApiError, setSignedOutHandler } from '@/api/mutator'
import { ChangePasswordPage } from '@/features/auth/ChangePasswordPage'
import { SignInPage } from '@/features/auth/SignInPage'
import { Logo } from './Logo'
import { SessionContext, sessionOf } from './useSession'

/**
 * Who is signed in decides what is shown: nobody (or a session that ended - any 401) → sign-in, a temporary password
 * → "set your own password", otherwise the app. The address stays as it was, so a copied link opens after sign-in.
 */
export function SessionGate({ children }: { children: ReactNode }) {
  const client = useQueryClient()
  const me = useMe<MeResponse, ApiError>({ query: { retry: false, staleTime: Infinity } })
  const session = useMemo(() => (me.data ? sessionOf(me.data) : null), [me.data])

  useEffect(() => {
    // a session that ended while the page was open (expired, signed out elsewhere, account blocked)
    setSignedOutHandler(() => {
      if (client.getQueryData(getMeQueryKey())) void client.resetQueries()
    })
  }, [client])

  if (me.isPending)
    return (
      <div className="grid min-h-svh place-items-center bg-background" aria-busy="true">
        <span className="grid size-10 animate-pulse place-items-center rounded-md bg-signal">
          <Logo className="size-6 text-sidebar" />
        </span>
      </div>
    )
  if (me.isError && me.error.status !== 401)
    return (
      <div className="grid min-h-svh place-items-center bg-background p-6 text-center">
        <div role="alert">
          <p className="font-heading text-2xl font-semibold">The server does not answer</p>
          <p className="mt-1 text-sm text-muted-foreground">{me.error.message} Try again in a moment.</p>
        </div>
      </div>
    )

  if (!session) return <SignInPage />
  if (session.me.mustChangePassword) return <ChangePasswordPage username={session.me.username} />
  return <SessionContext.Provider value={session}>{children}</SessionContext.Provider>
}
