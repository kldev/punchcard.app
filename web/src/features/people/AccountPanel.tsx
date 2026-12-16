import { BanIcon, KeyRoundIcon, LockOpenIcon, ShieldCheckIcon } from 'lucide-react'
import { toast } from 'sonner'
import { useChangeAccountStatus, useListSignIns, useResetPassword } from '@/api/endpoints/accounts/accounts'
import type { ListAccountsResponse } from '@/api/models'
import { Button } from '@/components/ui/button'
import { showError } from '@/lib/errors'
import { dayTime } from '@/lib/format'
import { ActAsButton } from './ActAsButton'
import { lockedNow, temporaryPassword, usePeopleChanged } from './people-data'
import { RolesEditor } from './RolesEditor'

/**
 * The account of a person: roles (saved with the card), and actions that work at once: a temporary password (it also
 * lifts a lock after wrong passwords: the API has no other unlock), block or unblock, act as the account (an owner), and
 * the last sign-ins.
 */
export function AccountPanel({
  account,
  name,
  own,
  lastOwner,
  roles,
  onRoles,
  onPassword,
  now,
}: {
  account: ListAccountsResponse
  name: string
  own: boolean
  lastOwner: boolean
  roles: string[]
  onRoles: (roles: string[]) => void
  onPassword: (shown: { username: string; password: string }) => void
  now: number
}) {
  const id = Number(account.id)
  const signIns = useListSignIns(id, { PageSize: 4 })
  const reset = useResetPassword()
  const status = useChangeAccountStatus()
  const changed = usePeopleChanged()
  const locked = lockedNow(account, now)
  const blocked = account.status === 'blocked'

  function newPassword() {
    const password = temporaryPassword()
    reset.mutate(
      { id, data: { password } },
      {
        onSuccess: async () => {
          await changed()
          onPassword({ username: account.username, password })
        },
        onError: showError,
      },
    )
  }

  function setStatus(next: 'active' | 'blocked') {
    status.mutate(
      { id, data: { status: next } },
      {
        onSuccess: async () => {
          await changed()
          toast.success(next === 'blocked' ? `${account.username} blocked; their sessions ended.` : `${account.username} can sign in again.`)
        },
        onError: showError,
      },
    )
  }

  return (
    <>
      <p className="text-sm">
        Username <code className="font-mono font-medium">{account.username}</code>
        {Number(account.failedAttempts) > 0 && <span className="text-muted-foreground"> · {account.failedAttempts} wrong passwords in a row</span>}
      </p>
      <RolesEditor own={own} lastOwner={lastOwner} roles={roles} onChange={onRoles} />
      {!own && (
        <div className="flex flex-wrap gap-2">
          <Button type="button" size="sm" variant="outline" onClick={newPassword} disabled={reset.isPending}>
            {locked ? <LockOpenIcon /> : <KeyRoundIcon />} {locked ? 'Unlock with a new password' : 'Reset password'}
          </Button>
          {blocked ? (
            <Button type="button" size="sm" variant="outline" onClick={() => setStatus('active')} disabled={status.isPending}>
              <ShieldCheckIcon /> Unblock account
            </Button>
          ) : (
            <Button type="button" size="sm" variant="outline" className="text-deduction" onClick={() => setStatus('blocked')} disabled={status.isPending}>
              <BanIcon /> Block account
            </Button>
          )}
          <ActAsButton accountId={id} username={account.username} name={name} own={own} />
        </div>
      )}
      {own && <p className="text-xs text-muted-foreground">Your own password you change in your account menu; nobody blocks themself.</p>}
      <div>
        <p className="mb-1 text-xs font-medium text-muted-foreground">Last sign-ins</p>
        <ul className="space-y-0.5 font-mono text-xs">
          {(signIns.data?.content ?? []).map((s) => (
            <li key={s.attemptedAt} className={s.result === 'signed_in' ? '' : 'text-deduction'}>
              {dayTime(`${s.attemptedAt}Z`)} · {s.result.replaceAll('_', ' ')} · {s.ipAddress ?? '-'}
            </li>
          ))}
          {signIns.data?.content.length === 0 && <li className="text-muted-foreground">none</li>}
        </ul>
      </div>
    </>
  )
}
