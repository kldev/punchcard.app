import { ArrowRightIcon, ClipboardCheckIcon, FolderKanbanIcon, LockIcon, type LucideIcon } from 'lucide-react'
import { useState } from 'react'
import { useListAccounts } from '@/api/endpoints/accounts/accounts'
import { useProjectsWithoutPeople } from '@/api/endpoints/reports/reports'
import type { ListMonthsResponse } from '@/api/models'
import { useSession } from '@/app/useSession'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { lockedNow } from '@/features/people/people-data'
import { dayTime, hours, monthName } from '@/lib/format'

interface Item {
  icon: LucideIcon
  title: string
  detail: string
  href: string
  tone?: 'bad'
}

/** Decisions that wait for this person, by what they may do: months to approve, locked accounts, active projects with nobody. */
export function WaitingCard({ today, toApprove }: { today: string; toApprove: { list: ListMonthsResponse[] | undefined; loading: boolean } }) {
  const { can } = useSession()
  const [now] = useState(() => Date.now())
  const accounts = useListAccounts({ PageSize: 100 }, { query: { enabled: can('manage_accounts') } })
  const projects = useProjectsWithoutPeople({ From: today, To: today }, { query: { enabled: can('open_project_reports') } })
  const nobody = (projects.data?.rows ?? []).filter((p) => p.status === 'active').length

  const items: Item[] = [
    ...(toApprove.list ?? []).map((m) => ({
      icon: ClipboardCheckIcon,
      title: `${m.employeeName} · ${monthName(m.month)}`,
      detail: `Sent for your approval: ${hours(m.hours)}${Number(m.longDays) ? `, ${m.longDays} long ${Number(m.longDays) === 1 ? 'day' : 'days'}` : ''}.`,
      href: '/approvals',
    })),
    ...(accounts.data?.content ?? [])
      .filter((a) => lockedNow(a, now))
      .map((a) => ({
        icon: LockIcon,
        title: `Account ${a.username} locked`,
        detail: `Until ${dayTime(`${a.lockedUntil}Z`)} - unlock it if it was really them.`,
        href: '/people',
        tone: 'bad' as const,
      })),
    ...(nobody
      ? [
          {
            icon: FolderKanbanIcon,
            title: `${nobody} active ${nobody === 1 ? 'project has' : 'projects have'} nobody`,
            detail: 'Not an error - but nobody can record hours on them.',
            href: '/reports?tab=without',
          },
        ]
      : []),
  ]
  const loading = toApprove.loading || accounts.isLoading || projects.isLoading

  return (
    <Card>
      <CardHeader>
        <CardTitle>Waiting for you</CardTitle>
        <CardDescription>
          {loading ? 'Looking…' : items.length ? `${items.length} ${items.length === 1 ? 'thing' : 'things'} to decide.` : 'Nothing - other people decide on your months.'}
        </CardDescription>
      </CardHeader>
      <CardContent>
        {loading ? (
          <Skeleton className="h-24 w-full" />
        ) : (
          <ul className="divide-y">
            {items.map((i) => (
              <li key={i.title}>
                <a href={i.href} className="group flex items-center gap-3 py-2.5 outline-none focus-visible:bg-accent">
                  <span className={`grid size-8 shrink-0 place-items-center rounded-md ${i.tone === 'bad' ? 'bg-deduction/10 text-deduction' : 'bg-secondary text-primary'}`}>
                    <i.icon className="size-4" />
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="block text-sm font-medium">{i.title}</span>
                    <span className="block text-sm text-muted-foreground">{i.detail}</span>
                  </span>
                  <ArrowRightIcon className="size-4 text-muted-foreground transition-transform group-hover:translate-x-0.5" />
                </a>
              </li>
            ))}
            {items.length === 0 && <li className="py-6 text-center text-sm text-muted-foreground">You are all caught up.</li>}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}
