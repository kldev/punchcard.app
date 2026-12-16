/** Why a cell cannot be typed in; the API refuses the same (51004, 51005, 51006, 51901). */
export type ClosedReason = 'outside assignment' | 'project not active' | 'future' | 'month sent' | 'month approved'

export type CellState = 'saved' | 'changed' | 'problem' | 'conflict'

/** What the sheet needs to draw one cell; the page decides it from the API data and what was typed. */
export interface CellView {
  /** Minutes counted in the sums (the typed number while typing). */
  minutes: number
  /** Text in the input while it differs from the saved number. */
  text?: string
  state: CellState
  closed: ClosedReason | null
  problem?: string
  /** Conflict: the number saved elsewhere since the page read the week. */
  theirs?: number
  note?: string
  /** Approver view: written after the last return, with the number before. */
  changedFrom?: number
}

export const closedLabel: Record<ClosedReason, string> = {
  'outside assignment': 'Outside your assignment',
  'project not active': 'The project is not active',
  future: 'In the future',
  'month sent': 'The month is sent for approval',
  'month approved': 'The month is approved',
}

export const cellKey = (code: string, day: string) => `${code}|${day}`
