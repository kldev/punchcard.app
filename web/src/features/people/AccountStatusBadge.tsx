import { BanIcon, CircleCheckIcon, KeyRoundIcon, LockIcon, UserXIcon } from 'lucide-react'
import { cn } from 'cn'
import type { ListAccountsResponse } from '@/api/models'
import { dayTime } from '@/lib/format'
import { lockedNow } from './people-data'

type Look = { label: string; className: string; icon: typeof LockIcon }

/** What the owner needs to know about an account at a glance: works, locked for now, blocked, password to change, none. */
function accountLook(account: ListAccountsResponse | null | undefined, now: number): Look {
  if (!account) return { label: 'No account', className: 'bg-secondary text-muted-foreground ring-1 ring-border', icon: UserXIcon }
  if (account.status === 'blocked') return { label: 'Blocked', className: 'bg-deduction/12 text-deduction', icon: BanIcon }
  if (account.lockedUntil && lockedNow(account, now))
    return { label: `Locked until ${dayTime(`${account.lockedUntil}Z`)}`, className: 'bg-deduction/12 text-deduction', icon: LockIcon }
  if (account.mustChangePassword) return { label: 'Must change password', className: 'bg-signal/25 text-shift-1-foreground', icon: KeyRoundIcon }
  return { label: 'Active', className: 'bg-leave text-leave-foreground', icon: CircleCheckIcon }
}

export function AccountStatusBadge({ account, now }: { account: ListAccountsResponse | null | undefined; now: number }) {
  const { label, className, icon: Icon } = accountLook(account, now)
  return (
    <span className={cn('inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-xs font-medium whitespace-nowrap', className)}>
      <Icon className="size-3" /> {label}
    </span>
  )
}
