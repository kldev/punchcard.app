import { EmptyRow, SelectableRow } from '@/components/common/table-parts'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { dayTime, shortDay } from '@/lib/format'
import { AccountStatusBadge } from './AccountStatusBadge'
import { roleLabel, type Person, type Role } from './people-data'

/** Every person with their account: who approves them, when they work, roles beyond employee, and how the account is. */
export function PeopleTable({ people, meId, today, now, onOpen }: { people: Person[]; meId: string; today: string; now: number; onOpen: (p: Person) => void }) {
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Person</TableHead>
          <TableHead>Supervisor</TableHead>
          <TableHead>Employed</TableHead>
          <TableHead>Username</TableHead>
          <TableHead>Roles</TableHead>
          <TableHead>Account</TableHead>
          <TableHead>Last sign-in</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {people.map(({ employee: e, account: a }) => (
          <SelectableRow key={String(e.id)} onSelect={() => onOpen({ employee: e, account: a })} label={`${e.name}: open`}>
            <TableCell className="font-medium">
              {e.name}
              {a && String(a.id) === meId && <span className="ml-1.5 text-xs font-normal text-muted-foreground">you</span>}
            </TableCell>
            <TableCell className="text-sm">{e.supervisorName ?? <span className="text-muted-foreground">- owners approve</span>}</TableCell>
            <TableCell className="font-mono text-[0.8125rem] whitespace-nowrap">
              {e.employedFrom > today ? <span className="font-sans text-xs text-[#b86c06]">starts {shortDay(e.employedFrom)}</span> : shortDay(e.employedFrom)}
              {e.employedTo && (
                <span className={e.employedTo < today ? 'font-sans text-xs text-muted-foreground' : 'font-sans text-xs text-[#b86c06]'}>
                  {e.employedTo < today ? ' · left ' : ' · until '}
                  {shortDay(e.employedTo)}
                </span>
              )}
            </TableCell>
            <TableCell className="font-mono text-[0.8125rem]">{a?.username ?? '-'}</TableCell>
            <TableCell className="text-sm">
              {a &&
                (a.roles
                  .filter((r) => r !== 'employee')
                  .map((r) => roleLabel[r as Role] ?? r)
                  .join(', ') || <span className="text-muted-foreground">Employee</span>)}
            </TableCell>
            <TableCell>
              <AccountStatusBadge account={a} now={now} />
            </TableCell>
            <TableCell className="font-mono text-xs text-muted-foreground">{a?.lastSignInAt ? dayTime(`${a.lastSignInAt}Z`) : '-'}</TableCell>
          </SelectableRow>
        ))}
        {people.length === 0 && <EmptyRow colSpan={7}>Nobody matches.</EmptyRow>}
      </TableBody>
    </Table>
  )
}
