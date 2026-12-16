import type { ReactNode } from 'react'
import { CircleAlertIcon } from 'lucide-react'

/** A refusal above a form, in the deduction colour. */
export function FormAlert({ children }: { children: ReactNode }) {
  return (
    <div role="alert" className="flex gap-2 rounded-lg border border-deduction/40 bg-deduction/5 p-3 text-sm">
      <CircleAlertIcon className="mt-0.5 size-4 shrink-0 text-deduction" />
      <div>{children}</div>
    </div>
  )
}
