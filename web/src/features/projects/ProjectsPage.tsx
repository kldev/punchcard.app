import { useState } from 'react'
import { PlusIcon } from 'lucide-react'
import { useListAssignments } from '@/api/endpoints/assignments/assignments'
import { useListProjects } from '@/api/endpoints/projects/projects'
import type { ListProjectsResponse } from '@/api/models'
import { PageHeader } from '@/app/PageHeader'
import { projectStatuses, projectStatusLabel } from '@/components/hours/project-status'
import { Button } from '@/components/ui/button'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { Switch } from '@/components/ui/switch'
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { useToday } from '@/hooks/use-today'
import { ProjectDialog } from './ProjectDialog'
import { ProjectsTable } from './ProjectsTable'

const filters = ['all', ...projectStatuses] as const

/** Projects (design 13-14): filter by status, find the ones with nobody, open the wide card with assignments. */
export function ProjectsPage() {
  const today = useToday()
  const list = useListProjects({ PageSize: 100 })
  const now = useListAssignments({ On: today, PageSize: 100 })
  const [filter, setFilter] = useState<string>('all')
  const [nobody, setNobody] = useState(false)
  const [open, setOpen] = useState<ListProjectsResponse | 'new' | null>(null)

  const projects = list.data?.content ?? []
  const people = new Map<string, string[]>()
  for (const a of now.data?.content ?? []) people.set(a.projectCode, [...(people.get(a.projectCode) ?? []), a.employeeName])
  const rows = projects.filter((p) => (filter === 'all' || p.status === filter) && (!nobody || Number(p.peopleNow) === 0))
  const count = (f: string) => projects.filter((p) => f === 'all' || p.status === f).length
  const activeEmpty = projects.filter((p) => p.status === 'active' && Number(p.peopleNow) === 0).length
  // the project open in the card, from the list read again after each change
  const current = open === 'new' || open === null ? open : (projects.find((p) => p.code === open.code) ?? open)

  return (
    <div className="space-y-5">
      <PageHeader
        eyebrow="Projects"
        title="Projects"
        description={`${projects.length} projects; ${activeEmpty} active ones have nobody assigned today. Hours are recorded only on an active project, by the people assigned to it.`}
        actions={
          <Button onClick={() => setOpen('new')}>
            <PlusIcon /> New project
          </Button>
        }
      />
      <div className="flex flex-wrap items-center justify-between gap-3">
        <Tabs value={filter} onValueChange={(v) => setFilter(String(v))}>
          <TabsList>
            {filters.map((f) => (
              <TabsTrigger key={f} value={f}>
                {f === 'all' ? 'All' : projectStatusLabel(f)} · {count(f)}
              </TabsTrigger>
            ))}
          </TabsList>
        </Tabs>
        <div className="flex items-center gap-2">
          <Switch id="nobody" checked={nobody} onCheckedChange={setNobody} />
          <Label htmlFor="nobody">Only with nobody today</Label>
        </div>
      </div>
      {list.isPending ? (
        <Skeleton className="h-72 w-full rounded-lg" />
      ) : list.isError ? (
        <div role="alert" className="rounded-lg border border-deduction/40 bg-deduction/5 p-4 text-sm">
          {list.error instanceof Error ? list.error.message : 'The projects did not load.'}{' '}
          <Button variant="link" className="px-0" onClick={() => void list.refetch()}>
            Try again
          </Button>
        </div>
      ) : (
        <ProjectsTable rows={rows} people={people} onOpen={setOpen} />
      )}
      {list.data?.hasMore && <p className="text-xs text-muted-foreground">Only the first 100 projects are shown.</p>}
      <ProjectDialog project={current} onClose={() => setOpen(null)} />
    </div>
  )
}
