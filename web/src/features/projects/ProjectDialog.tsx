import { useState } from 'react'
import type { ListProjectsResponse } from '@/api/models'
import { DialogForm, FormDialog } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { useToday } from '@/hooks/use-today'
import { shortDay } from '@/lib/format'
import { AssignmentsEditor } from './AssignmentsEditor'
import { ProjectFields } from './ProjectFields'
import { plannedText, plannedValue } from './projects-data'
import { useSaveProject, type ProjectForm } from './useSaveProject'

/** Wide project card: fields on the left, assignments on the right; closing is explained before it happens. */
export function ProjectDialog({ project, onClose }: { project: ListProjectsResponse | 'new' | null; onClose: () => void }) {
  return (
    <FormDialog open={project !== null} onClose={onClose} className="max-h-[94vh] overflow-y-auto sm:max-w-6xl">
      {project !== null && <ProjectCard project={project === 'new' ? null : project} onClose={onClose} />}
    </FormDialog>
  )
}

function ProjectCard({ project, onClose }: { project: ListProjectsResponse | null; onClose: () => void }) {
  const today = useToday()
  const [form, setForm] = useState<ProjectForm>({
    code: '',
    name: project?.name ?? '',
    status: project?.status ?? 'planned',
    startsOn: project?.startsOn ?? today,
    endsOn: project?.endsOn ?? '',
    planned: plannedText(project?.plannedHours ?? null),
  })
  const { save, close, busy } = useSaveProject(project)
  const plannedOk = !Number.isNaN(plannedValue(form.planned))
  const closed = project?.status === 'closed'

  return (
    <DialogForm
      title={project ? `${project.code} ${project.name}` : 'New project'}
      description={
        project
          ? closed
            ? 'The project is closed: it is final and does not change. Its hours stay in the reports.'
            : 'Hours can be recorded only while the project is active, and only by people assigned to it.'
          : 'A new project starts as planned. It may start with nobody assigned.'
      }
      submitLabel={project ? 'Save project' : 'Create project'}
      canSubmit={!closed && form.name.trim() !== '' && form.startsOn !== '' && plannedOk && (project !== null || form.code.trim().length >= 2)}
      busy={busy}
      onCancel={onClose}
      onSubmit={() => void save(form).then((ok) => ok && onClose())}
    >
      <div className={project ? 'grid gap-6 lg:grid-cols-[22rem_minmax(0,1fr)]' : ''}>
        <div className="grid content-start gap-4">
          <ProjectFields isNew={!project} saved={project?.status ?? 'planned'} form={form} onChange={setForm} />
          {!plannedOk && <p className="text-xs text-deduction">Planned hours are a number, such as 120 or 7.5.</p>}
          {project && !closed && (
            <div className="space-y-2 rounded-lg border border-dashed p-3">
              <p className="text-sm font-medium">Close the project</p>
              <p className="text-xs text-muted-foreground">
                Final: nobody can be assigned and no hours recorded. Assignments end on the last day ({project.endsOn ? shortDay(project.endsOn) : 'today'}
                ); refused while there are hours after it. Hours stay in the reports.
              </p>
              <Button type="button" size="sm" variant="outline" className="text-deduction" disabled={busy} onClick={() => void close().then((ok) => ok && onClose())}>
                Close project
              </Button>
            </div>
          )}
        </div>
        {project && <AssignmentsEditor project={project} />}
      </div>
    </DialogForm>
  )
}
