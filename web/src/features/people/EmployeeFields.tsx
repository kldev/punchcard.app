import { Field } from '@/components/common/Field'
import { DatePicker } from '@/components/DatePicker'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import type { Person } from './people-data'
import type { PersonForm } from './useSavePerson'

const nobody = 'none'

/**
 * The employee half of the card: name, supervisor and employment. The supervisor cannot be the person or anyone below
 * them (the API refuses a cycle too).
 */
export function EmployeeFields({
  id,
  people,
  form,
  onChange,
}: {
  /** null: a new employee. */
  id: string | null
  people: Person[]
  form: PersonForm
  onChange: (form: PersonForm) => void
}) {
  const below = (of: string): string[] =>
    people.filter((p) => String(p.employee.supervisorId) === of).flatMap((p) => [String(p.employee.id), ...below(String(p.employee.id))])
  const excluded = id ? new Set([id, ...below(id)]) : new Set<string>()
  const supervisors = [
    { value: nobody, label: 'Nobody - an owner approves' },
    ...people.filter((p) => p.employee.employed && !excluded.has(String(p.employee.id))).map((p) => ({ value: String(p.employee.id), label: p.employee.name })),
  ]

  return (
    <section className="grid content-start gap-4">
      <h3 className="font-mono text-[0.6875rem] tracking-[0.08em] text-primary/70 uppercase">Employee</h3>
      <Field label="Name" htmlFor="pe-name">
        <Input id="pe-name" value={form.name} onChange={(e) => onChange({ ...form, name: e.target.value })} autoFocus={id === null} />
      </Field>
      <Field label="Supervisor" htmlFor="pe-sup" hint="Approves this person's months. Not a role - it follows from this field.">
        <Select items={supervisors} value={form.supervisor || nobody} onValueChange={(v) => onChange({ ...form, supervisor: !v || v === nobody ? '' : v })}>
          <SelectTrigger id="pe-sup" className="w-full">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {supervisors.map((s) => (
              <SelectItem key={s.value} value={s.value}>
                {s.label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Employed from" htmlFor="pe-from">
          <DatePicker id="pe-from" value={form.from} onChange={(v) => onChange({ ...form, from: v })} />
        </Field>
        <Field label="Employed to" htmlFor="pe-to">
          <DatePicker id="pe-to" value={form.to} onChange={(v) => onChange({ ...form, to: v })} clearLabel="Open end" placeholder="Open end" />
        </Field>
      </div>
      {form.to && <p className="text-xs text-muted-foreground">Assignments must end by the last day (end them first); the account is blocked the day after.</p>}
    </section>
  )
}
