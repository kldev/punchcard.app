import { navigate, useLocation } from '@/app/router'
import { useSession } from '@/app/useSession'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { roleLabel, type Role } from '@/features/people/people-data'
import { useToday } from '@/hooks/use-today'
import { day, initialsOf } from '@/lib/format'
import { ChangePasswordCard } from './ChangePasswordCard'
import { OverviewTab } from './OverviewTab'
import { PermissionsTab } from './PermissionsTab'
import { SessionsCard } from './SessionsCard'
import { SignInsCard } from './SignInsCard'

const tabs = ['overview', 'permissions', 'security'] as const
type Tab = (typeof tabs)[number]

/** My account (design 23, 29-31): who I am, what I may do, my password, sessions and sign-ins. ?tab= opens a tab. */
export function AccountPage() {
  const { me } = useSession()
  const today = useToday()
  const { search } = useLocation()
  const tab: Tab = tabs.find((t) => t === search.get('tab')) ?? 'overview'
  const name = me.person?.name ?? me.username

  return (
    <div className="space-y-5">
      <section className="flex flex-wrap items-center gap-5 rounded-lg bg-sidebar p-6 text-sidebar-foreground sm:p-8">
        <Avatar className="size-16">
          <AvatarFallback className="bg-signal font-heading text-xl font-semibold text-sidebar">{initialsOf(name)}</AvatarFallback>
        </Avatar>
        <div className="flex-1 space-y-1">
          <p className="font-mono text-[0.6875rem] tracking-[0.18em] text-signal uppercase">My account</p>
          <h1 className="font-heading text-3xl font-semibold tracking-tight text-sidebar-accent-foreground">{name}</h1>
          <p className="text-sm">
            <code className="font-mono">{me.username}</code> · {me.roles.map((r) => roleLabel[r as Role] ?? r).join(' · ')}
            {me.person && ` · since ${day(me.person.employedFrom)}`}
          </p>
          {me.person && (
            <p className="text-sm text-sidebar-foreground/70">Months approved by {me.person.supervisorName ?? 'an owner'}</p>
          )}
        </div>
      </section>

      <Tabs value={tab} onValueChange={(v) => navigate(`/account?tab=${v}`, { replace: true })}>
        <TabsList>
          <TabsTrigger value="overview">Overview</TabsTrigger>
          <TabsTrigger value="permissions">Permissions</TabsTrigger>
          <TabsTrigger value="security">Security</TabsTrigger>
        </TabsList>
        <TabsContent value="overview" className="pt-4">
          <OverviewTab today={today} />
        </TabsContent>
        <TabsContent value="permissions" className="pt-4">
          <PermissionsTab />
        </TabsContent>
        <TabsContent value="security" className="grid gap-5 pt-4 lg:grid-cols-3">
          <ChangePasswordCard />
          <SessionsCard />
          <SignInsCard />
        </TabsContent>
      </Tabs>
    </div>
  )
}
