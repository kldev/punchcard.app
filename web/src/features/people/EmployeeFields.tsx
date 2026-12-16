import { useState } from 'react'
import { suggestEmployees } from '@/api/endpoints/employees/employees'
import type { Suggestion } from '@/api/models'
import { Field } from '@/components/common/Field'
import { SuggestField, type SuggestSource } from '@/components/common/SuggestField'
import { DatePicker } from '@/components/DatePicker'
import { Input } from '@/components/ui/input'
import type { PersonForm } from './useSavePerson'

/** People who work here today, by name or username: the candidates for a supervisor. */
const employedPeople: SuggestSource = {
  key: ['/api/employees/suggestions', 'employed'],
  read: (search, signal) => suggestEmployees({ Search: search || undefined, Employed: true }, { signal }),
}

/**
 * The employee half of the card: name, supervisor and employment. The supervisor is picked from suggestions (the first
 * 25, the rest by typing); the person is not offered, and the API refuses anyone below them (51911, a cycle).
 */
export function EmployeeFields({
  id,
  supervisorName,
  form,
  onChange,
}: {
  /** null: a new employee. */
  id: string | null
  /** The name of the supervisor the person has now, shown until another one is picked. */
  supervisorName: string | null
  form: PersonForm
  onChange: (form: PersonForm) => void
}) {
  const [picked, setPicked] = useState<Suggestion | null>(null)
  const supervisor: Suggestion | null = !form.supervisor
    ? null
    : picked?.id === form.supervisor
      ? picked
      : { id: form.supervisor, label: supervisorName ?? form.supervisor, subTitle: null }

  return (
    <section className="grid content-start gap-4">
      <h3 className="font-mono text-[0.6875rem] tracking-[0.08em] text-primary/70 uppercase">Employee</h3>
      <Field label="Name" htmlFor="pe-name">
        <Input id="pe-name" value={form.name} onChange={(e) => onChange({ ...form, name: e.target.value })} autoFocus={id === null} />
      </Field>
      <Field label="Supervisor" htmlFor="pe-sup" hint="Approves this person's months. Not a role - it follows from this field.">
        <SuggestField
          id="pe-sup"
          source={employedPeople}
          value={supervisor}
          onChange={(s) => {
            setPicked(s)
            onChange({ ...form, supervisor: s?.id ?? '' })
          }}
          placeholder="Nobody - an owner approves"
          exclude={id ? [id] : []}
        />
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
