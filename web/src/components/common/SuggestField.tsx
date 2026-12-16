import { useState } from 'react'
import { keepPreviousData, useQuery, type QueryKey } from '@tanstack/react-query'
import type { Suggestion } from '@/api/models'
import { Combobox, ComboboxContent, ComboboxEmpty, ComboboxInput, ComboboxItem, ComboboxList } from '@/components/ui/combobox'
import { useDebounced } from '@/hooks/use-debounced'

/** At most this many come back (Suggestions.Top in the API): without a search the first ones, the rest by typing. */
const top = 25

/**
 * Where the suggestions come from: one endpoint that answers Suggestion[] (id, label, subTitle) for what is typed, such
 * as GET /api/employees/suggestions. [key] names it in the query cache.
 */
export interface SuggestSource {
  key: QueryKey
  read: (search: string, signal: AbortSignal) => Promise<Suggestion[]>
}

/**
 * A field that suggests as one types: the API filters (filter={null} here), 250 ms after the last key. Opened empty it
 * shows the first 25; whoever is not among them is found by typing part of the name. [value] null: nothing chosen,
 * [placeholder] then says what that means; the clear button chooses nothing. [exclude]: ids never offered (the person
 * themselves).
 */
export function SuggestField({
  id,
  source,
  value,
  onChange,
  placeholder,
  exclude = [],
}: {
  id: string
  source: SuggestSource
  value: Suggestion | null
  onChange: (value: Suggestion | null) => void
  placeholder: string
  exclude?: string[]
}) {
  const [typed, setTyped] = useState('')
  // the input shows the chosen label: that is no search, the list opens with everybody
  const search = useDebounced(value && typed === value.label ? '' : typed.trim())
  const found = useQuery({
    queryKey: [...source.key, search],
    queryFn: ({ signal }) => source.read(search, signal),
    placeholderData: keepPreviousData,
  })
  const offered = (found.data ?? []).filter((s) => !exclude.includes(s.id))
  const items = value && !offered.some((s) => s.id === value.id) ? [value, ...offered] : offered

  return (
    <Combobox
      items={items}
      filter={null}
      value={value}
      onValueChange={(v: Suggestion | null) => onChange(v)}
      onInputValueChange={setTyped}
      itemToStringLabel={(s: Suggestion) => s.label}
      isItemEqualToValue={(a: Suggestion, b: Suggestion) => a.id === b.id}
    >
      <ComboboxInput id={id} placeholder={placeholder} showClear={value !== null} className="w-full" />
      <ComboboxContent>
        <ComboboxEmpty>{found.isFetching ? 'Searching...' : 'Nobody found. Type part of the name or the username.'}</ComboboxEmpty>
        <ComboboxList>
          {(s: Suggestion) => (
            <ComboboxItem key={s.id} value={s}>
              <span className="grid">
                <span>{s.label}</span>
                {s.subTitle && <span className="font-mono text-xs text-muted-foreground">{s.subTitle}</span>}
              </span>
            </ComboboxItem>
          )}
        </ComboboxList>
        {(found.data?.length ?? 0) >= top && (
          <p className="border-t px-3 py-2 text-xs text-muted-foreground">The first {top} shown - type to find the others.</p>
        )}
      </ComboboxContent>
    </Combobox>
  )
}
