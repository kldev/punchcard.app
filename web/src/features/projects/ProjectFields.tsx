import { Field } from '@/components/common/Field'
import { DatePicker } from '@/components/DatePicker'
import { nextStatuses, projectStatusLabel, type ProjectStatus } from '@/components/hours/project-status'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import type { ProjectForm } from './useSaveProject'

/**
 * The fields of a project. A new one gets a code and starts as planned; an existing one shows only the statuses it may go
 * to now (closing is its own action below).
 */
export function ProjectFields({ isNew, saved, form, onChange }: { isNew: boolean; saved: string; form: ProjectForm; onChange: (form: ProjectForm) => void }) {
  const statusItems = [saved, ...(nextStatuses[saved as ProjectStatus] ?? [])].map((s) => ({ value: s, label: projectStatusLabel(s) }))
  return (
    <div className="grid content-start gap-4">
      {isNew && (
        <Field label="Code" htmlFor="p-code" hint="2 to 20 letters, digits or dashes, starting with a letter, such as PRJ-21. It never changes.">
          <Input id="p-code" value={form.code} onChange={(e) => onChange({ ...form, code: e.target.value.toUpperCase() })} className="font-mono" autoFocus />
        </Field>
      )}
      <Field label="Name" htmlFor="p-name">
        <Input id="p-name" value={form.name} onChange={(e) => onChange({ ...form, name: e.target.value })} />
      </Field>
      {!isNew && (
        <Field label="Status" htmlFor="p-status" hint="Hours are recorded only while the project is active.">
          <Select items={statusItems} value={form.status} onValueChange={(v) => onChange({ ...form, status: v ?? saved })} disabled={saved === 'closed'}>
            <SelectTrigger id="p-status" className="w-full">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {statusItems.map((s) => (
                <SelectItem key={s.value} value={s.value}>
                  {s.label}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </Field>
      )}
      <div className="grid grid-cols-2 gap-3">
        <Field label="Starts on" htmlFor="p-from">
          <DatePicker id="p-from" value={form.startsOn} onChange={(v) => onChange({ ...form, startsOn: v })} />
        </Field>
        <Field label="Ends on" htmlFor="p-to">
          <DatePicker id="p-to" value={form.endsOn} onChange={(v) => onChange({ ...form, endsOn: v })} clearLabel="Open end" placeholder="Open end" />
        </Field>
      </div>
      <Field label="Planned hours" htmlFor="p-plan" hint="Optional - to compare with how many it took.">
        <Input id="p-plan" inputMode="decimal" value={form.planned} onChange={(e) => onChange({ ...form, planned: e.target.value })} className="font-mono" />
      </Field>
    </div>
  )
}
