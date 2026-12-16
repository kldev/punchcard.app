import { useState } from 'react'
import { PlusIcon } from 'lucide-react'
import { toast } from 'sonner'
import { useCreateAssignment } from '@/api/endpoints/assignments/assignments'
import { useListEmployees } from '@/api/endpoints/employees/employees'
import type { ListProjectsResponse } from '@/api/models'
import { Field } from '@/components/common/Field'
import { DatePicker } from '@/components/DatePicker'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { useToday } from '@/hooks/use-today'
import { showError } from '@/lib/errors'
import { shortDay, toIsoDate } from '@/lib/format'
import { useProjectsChanged } from './projects-data'

/** Assign a person who works here now, within the project's dates (the API also checks the employment, 51024). */
export function AssignForm({ project }: { project: ListProjectsResponse }) {
  const today = useToday()
  const employees = useListEmployees({ Employed: true, PageSize: 100 })
  const create = useCreateAssignment()
  const changed = useProjectsChanged()
  const people = (employees.data?.content ?? []).map((e) => ({ value: String(e.id), label: e.name }))
  const [person, setPerson] = useState('')
  const [from, setFrom] = useState(project.startsOn > today ? project.startsOn : today)
  const [to, setTo] = useState(project.endsOn ?? '')
  const outside = (d: Date) => {
    const iso = toIsoDate(d)
    return iso < project.startsOn || (project.endsOn !== null && iso > project.endsOn)
  }

  function assign() {
    const name = people.find((p) => p.value === person)?.label ?? 'The person'
    create.mutate(
      { data: { employeeId: Number(person), projectCode: project.code, from, to: to || null } },
      {
        onSuccess: async () => {
          await changed()
          toast.success(`${name} assigned to ${project.code} from ${shortDay(from)}.`)
          setPerson('')
        },
        onError: showError,
      },
    )
  }

  return (
    <div className="grid items-end gap-3 rounded-lg bg-secondary/60 p-3 ring-1 ring-border sm:grid-cols-[1fr_auto_auto_auto]">
      <Field label="Assign a person" htmlFor="asg-person">
        <Select items={people} value={person || null} onValueChange={(v) => setPerson(v ?? '')}>
          <SelectTrigger id="asg-person" className="w-full bg-card">
            <SelectValue placeholder="Person" />
          </SelectTrigger>
          <SelectContent>
            {people.map((p) => (
              <SelectItem key={p.value} value={p.value}>
                {p.label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </Field>
      <Field label="From" htmlFor="asg-from">
        <DatePicker id="asg-from" value={from} onChange={setFrom} isDisabled={outside} disabledHint="Within the project's dates" />
      </Field>
      <Field label="To" htmlFor="asg-to">
        <DatePicker id="asg-to" value={to} onChange={setTo} isDisabled={(d) => outside(d) || toIsoDate(d) < from} clearLabel="Open end" placeholder="Open end" />
      </Field>
      <Button type="button" disabled={!person || !from || create.isPending} onClick={assign}>
        <PlusIcon /> Assign
      </Button>
    </div>
  )
}
