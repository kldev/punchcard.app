import type { ReactNode } from 'react'
import { useSession } from '@/app/useSession'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { AssignmentsCard } from '@/features/home/AssignmentsCard'
import { roleLabel, type Role } from '@/features/people/people-data'
import { day } from '@/lib/format'

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="grid grid-cols-[10rem_1fr] gap-3 py-2.5 text-sm">
      <dt className="text-muted-foreground">{label}</dt>
      <dd>{children}</dd>
    </div>
  )
}

/** Who I am in the company: kept by the owners, so read-only here, with who to ask to change it. */
export function OverviewTab({ today }: { today: string }) {
  const { me, can } = useSession()
  const p = me.person
  return (
    <div className="grid gap-5 lg:grid-cols-[minmax(0,1.3fr)_minmax(0,1fr)]">
      <Card>
        <CardHeader>
          <CardTitle>In the company</CardTitle>
          <CardDescription>Kept by the owners. Something wrong? Ask an owner - there is no self-service edit.</CardDescription>
        </CardHeader>
        <CardContent>
          <dl className="divide-y">
            <Row label="Name">{p?.name ?? <span className="text-muted-foreground">no person - a technical account</span>}</Row>
            <Row label="Username">
              <code className="font-mono">{me.username}</code>
            </Row>
            <Row label="Roles">{me.roles.map((r) => roleLabel[r as Role] ?? r).join(' · ')}</Row>
            {p && (
              <>
                <Row label="Employed">
                  since {day(p.employedFrom)}
                  {p.employedTo && ` until ${day(p.employedTo)}`}
                </Row>
                <Row label="Supervisor">{p.supervisorName ?? <span className="text-muted-foreground">nobody - an owner approves your months</span>}</Row>
                <Row label="Your people">{p.people.length ? p.people.join(', ') : <span className="text-muted-foreground">nobody reports to you</span>}</Row>
              </>
            )}
          </dl>
        </CardContent>
      </Card>
      {can('record_own_hours') && <AssignmentsCard today={today} />}
    </div>
  )
}
