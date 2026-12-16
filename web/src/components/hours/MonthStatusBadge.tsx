import { CheckIcon, CornerUpLeftIcon, PencilLineIcon, SendIcon } from 'lucide-react'
import { cn } from 'cn'

/** The statuses of a month (src/Punchcard.Api/Common/Months.cs, MonthStatus). */
export type MonthStatus = 'draft' | 'submitted' | 'approved' | 'returned'

const look: Record<MonthStatus, { label: string; className: string; icon: typeof CheckIcon }> = {
  draft: { label: 'Draft', className: 'bg-secondary text-secondary-foreground ring-1 ring-border', icon: PencilLineIcon },
  submitted: { label: 'Sent', className: 'bg-shift-2 text-shift-2-foreground', icon: SendIcon },
  approved: { label: 'Approved', className: 'bg-leave text-leave-foreground', icon: CheckIcon },
  returned: { label: 'Returned', className: 'bg-deduction/12 text-deduction', icon: CornerUpLeftIcon },
}

/** Month status with an icon, never colour alone. An unknown status shows as it came. */
export function MonthStatusBadge({ status, prefix, className }: { status: string; prefix?: string; className?: string }) {
  const known = look[status as MonthStatus]
  const Icon = known?.icon ?? PencilLineIcon
  return (
    <span
      className={cn(
        'inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-xs font-medium whitespace-nowrap',
        known?.className ?? 'bg-secondary',
        className,
      )}
    >
      <Icon className="size-3" />
      {prefix && <span className="font-normal">{prefix}</span>}
      {known?.label ?? status}
    </span>
  )
}
