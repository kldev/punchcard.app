import { useQueryClient } from '@tanstack/react-query'

/** After a change of a project or an assignment: projects, assignments, weeks and reports read again. */
export function useProjectsChanged() {
  const client = useQueryClient()
  return () =>
    client.invalidateQueries({ predicate: (q) => /^\/api\/(projects|assignments|reports|my\/weeks|my\/assignments)/.test(String(q.queryKey[0])) })
}

/** Hours as the planned-hours field shows them: "120", "7.5"; '' for none. */
export const plannedText = (hours: number | string | null) => (hours === null ? '' : String(Number(hours)))

/** The planned-hours field as the API takes it: null for none, NaN for text that is not a number. */
export const plannedValue = (text: string) => (text.trim() === '' ? null : Number(text.trim().replace(',', '.')))
