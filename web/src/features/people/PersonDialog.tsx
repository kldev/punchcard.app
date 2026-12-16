import { useState } from 'react'
import { useSession } from '@/app/useSession'
import { DialogForm, FormDialog } from '@/components/common/FormDialog'
import { useToday } from '@/hooks/use-today'
import { AccountPanel } from './AccountPanel'
import { AccountStatusBadge } from './AccountStatusBadge'
import { EmployeeFields } from './EmployeeFields'
import { NoAccountPanel } from './NoAccountPanel'
import { PersonAssignments } from './PersonAssignments'
import type { Person } from './people-data'
import { useSavePerson, type PersonForm } from './useSavePerson'

export interface PersonDialogProps {
  /** null: closed; 'new': a new employee. */
  person: Person | 'new' | null
  meId: string
  owners: number
  now: number
  onClose: () => void
  onPassword: (shown: { username: string; password: string }) => void
}

/**
 * Wide card of one person: employment and supervisor on the left, the account with roles and actions on the right, and
 * below them the person's assignments for who manages them.
 */
export function PersonDialog(props: PersonDialogProps) {
  return (
    <FormDialog open={props.person !== null} onClose={props.onClose} className="max-h-[94vh] overflow-y-auto sm:max-w-5xl">
      {props.person !== null && <PersonCard {...props} person={props.person === 'new' ? null : props.person} />}
    </FormDialog>
  )
}

function PersonCard({ person, meId, owners, now, onClose, onPassword }: Omit<PersonDialogProps, 'person'> & { person: Person | null }) {
  const today = useToday()
  const { can } = useSession()
  const e = person?.employee
  const account = person?.account
  const [form, setForm] = useState<PersonForm>({
    name: e?.name ?? '',
    supervisor: e?.supervisorId == null ? '' : String(e.supervisorId),
    from: e?.employedFrom ?? today,
    to: e?.employedTo ?? '',
    roles: null,
  })
  const { save, busy } = useSavePerson(person)

  return (
    <DialogForm
      title={e?.name ?? 'New employee'}
      description="Changes are written to the audit with your name. A person with hours is never deleted - employment ends instead."
      submitLabel={person ? 'Save' : 'Add employee'}
      canSubmit={form.name.trim() !== '' && form.from !== ''}
      busy={busy}
      onCancel={onClose}
      onSubmit={() => void save(form).then((ok) => ok && onClose())}
    >
      <div className="grid gap-6 lg:grid-cols-2">
        <EmployeeFields id={e ? String(e.id) : null} supervisorName={e?.supervisorName ?? null} form={form} onChange={setForm} />
        {person && (
          <section className="grid content-start gap-4">
            <h3 className="flex items-center justify-between font-mono text-[0.6875rem] tracking-[0.08em] text-primary/70 uppercase">
              Account
              <span className="font-sans tracking-normal normal-case">
                <AccountStatusBadge account={account} now={now} />
              </span>
            </h3>
            {account ? (
              <AccountPanel
                account={account}
                name={person.employee.name}
                own={String(account.id) === meId}
                lastOwner={account.roles.includes('owner') && account.status === 'active' && owners <= 1}
                roles={form.roles ?? account.roles}
                onRoles={(roles) => setForm({ ...form, roles })}
                onPassword={onPassword}
                now={now}
              />
            ) : (
              <NoAccountPanel employeeId={Number(person.employee.id)} name={person.employee.name} onPassword={onPassword} />
            )}
          </section>
        )}
      </div>
      {person && can('manage_assignments') && <PersonAssignments employeeId={Number(person.employee.id)} name={person.employee.name} />}
    </DialogForm>
  )
}
