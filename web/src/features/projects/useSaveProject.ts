import { useState } from 'react'
import { toast } from 'sonner'
import {
  useChangePlannedHours,
  useChangeProjectDates,
  useChangeProjectStatus,
  useCreateProject,
  useRenameProject,
} from '@/api/endpoints/projects/projects'
import type { ListProjectsResponse } from '@/api/models'
import { showError } from '@/lib/errors'
import { plannedValue, useProjectsChanged } from './projects-data'

export interface ProjectForm {
  code: string
  name: string
  status: string
  startsOn: string
  /** '' = open end. */
  endsOn: string
  planned: string
}

/**
 * Saves the card: a new project, or only what changed of one that exists, each through its own endpoint (name, dates,
 * planned hours, status), one after another. The first refusal stops the rest and shows; the list is read again.
 */
export function useSaveProject(project: ListProjectsResponse | null) {
  const create = useCreateProject()
  const rename = useRenameProject()
  const dates = useChangeProjectDates()
  const planned = useChangePlannedHours()
  const status = useChangeProjectStatus()
  const changed = useProjectsChanged()
  const [busy, setBusy] = useState(false)

  async function save(form: ProjectForm) {
    const endsOn = form.endsOn === '' ? null : form.endsOn
    const plannedHours = plannedValue(form.planned)
    setBusy(true)
    try {
      if (!project) {
        const created = await create.mutateAsync({ data: { code: form.code.trim(), name: form.name.trim(), startsOn: form.startsOn, endsOn, plannedHours } })
        toast.success(`${created.code} created as planned. Open it to assign people and start it.`)
        return true
      }
      const code = project.code
      if (form.name.trim() !== project.name) await rename.mutateAsync({ code, data: { name: form.name.trim() } })
      if (form.startsOn !== project.startsOn || endsOn !== project.endsOn) await dates.mutateAsync({ code, data: { startsOn: form.startsOn, endsOn } })
      if (plannedHours !== (project.plannedHours === null ? null : Number(project.plannedHours))) await planned.mutateAsync({ code, data: { plannedHours } })
      if (form.status !== project.status) await status.mutateAsync({ code, data: { status: form.status } })
      toast.success(`${code} saved.`)
      return true
    } catch (error) {
      showError(error)
      return false
    } finally {
      await changed()
      setBusy(false)
    }
  }

  async function close() {
    if (!project) return false
    setBusy(true)
    try {
      await status.mutateAsync({ code: project.code, data: { status: 'closed' } })
      toast.success(`${project.code} closed; its assignments ended.`)
      return true
    } catch (error) {
      showError(error)
      return false
    } finally {
      await changed()
      setBusy(false)
    }
  }

  return { save, close, busy }
}
