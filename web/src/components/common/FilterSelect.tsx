import { Field } from '@/components/common/Field'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'

const all = '__all'

/** One filter of a list: a choice of values, or all of them ('' = all). As tall as the DatePicker next to it. */
export function FilterSelect({
  id,
  label,
  allLabel,
  items,
  value,
  onChange,
}: {
  id: string
  label: string
  allLabel: string
  items: readonly { value: string; label: string }[]
  value: string
  onChange: (value: string) => void
}) {
  const choices = [{ value: all, label: allLabel }, ...items]
  return (
    <Field label={label} htmlFor={id}>
      <Select items={choices} value={value || all} onValueChange={(v) => onChange(!v || v === all ? '' : v)}>
        <SelectTrigger id={id} className="w-48 bg-card data-[size=default]:h-9">
          <SelectValue />
        </SelectTrigger>
        <SelectContent>
          {choices.map((c) => (
            <SelectItem key={c.value} value={c.value}>
              {c.label}
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
    </Field>
  )
}
