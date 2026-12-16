import { toast } from 'sonner'
import { useChangeAssignmentDates, useDeleteAssignment } from '@/api/endpoints/assignments/assignments'
import type { ListAssignmentsResponse } from '@/api/models'
import { useToday } from '@/hooks/use-today'
import { showError } from '@/lib/errors'
import { useProjectsChanged } from './projects-data'

/**
 * Ends an assignment today, or deletes it when it has not started yet (no hours then). The API keeps the rules: not
 * shortened past a day with hours (51026), one with hours is ended, not deleted (51027), a closed project stays (51912).
 * `canEnd` says whether the button makes sense: not ended, not ending today, the project not closed.
 */
export function useEndAssignment() {
  const today = useToday()
  const end = useChangeAssignmentDates()
  const remove = useDeleteAssignment()
  const changed = useProjectsChanged()

  function act(a: ListAssignmentsResponse, who: string) {
    const onError = showError
    const onSuccess = async () => {
      await changed()
      toast.success(a.from > today ? `${who} assignment deleted.` : `${who} assignment ends today.`)
    }
    if (a.from > today) remove.mutate({ id: Number(a.id) }, { onSuccess, onError })
    else end.mutate({ id: Number(a.id), data: { from: a.from, to: today } }, { onSuccess, onError })
  }

  return {
    today,
    act,
    busy: end.isPending || remove.isPending,
    canEnd: (a: ListAssignmentsResponse) => !(a.to !== null && a.to <= today) && a.projectStatus !== 'closed',
    label: (a: ListAssignmentsResponse) => (a.from > today ? 'Delete' : 'End today'),
  }
}
