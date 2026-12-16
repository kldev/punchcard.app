import { CircleCheckBigIcon, CircleDotIcon, CircleIcon, CirclePauseIcon } from 'lucide-react'
import { cn } from 'cn'
import { projectStatusLabel, type ProjectStatus } from './project-status'

const look: Record<ProjectStatus, { className: string; icon: typeof CircleIcon }> = {
  active: { className: 'bg-leave text-leave-foreground', icon: CircleDotIcon },
  planned: { className: 'bg-shift-2 text-shift-2-foreground', icon: CircleIcon },
  on_hold: { className: 'bg-signal/25 text-shift-1-foreground', icon: CirclePauseIcon },
  closed: { className: 'bg-secondary text-muted-foreground ring-1 ring-border', icon: CircleCheckBigIcon },
}

export function ProjectStatusBadge({ status }: { status: string }) {
  const { className, icon: Icon } = look[status as ProjectStatus] ?? look.closed
  return (
    <span className={cn('inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-xs font-medium whitespace-nowrap', className)}>
      <Icon className="size-3" /> {projectStatusLabel(status)}
    </span>
  )
}
