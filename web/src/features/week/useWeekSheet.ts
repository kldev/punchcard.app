import { useState } from 'react'
import type { GetWeekResponse, SaveWeekCellInput } from '@/api/models'
import type { ApiProblem } from '@/api/mutator'
import { cellKey, type CellView } from '@/components/hours/cell'
import { parseHours } from '@/lib/format'
import { closedReason } from './week-rules'

interface Draft {
  /** What was typed; none when only the note changed. */
  text?: string
  /** null while the text is not a valid number of hours. */
  minutes: number | null
  problem?: string
  /** A new note ('' none); undefined: the saved note stays. */
  note?: string
}

interface Saved {
  minutes: number
  note: string | null
  rowVersion: string
}

/** The cells the API has, by cellKey. */
const savedOf = (week: GetWeekResponse | undefined) =>
  new Map<string, Saved>(
    (week?.rows ?? []).flatMap((r) =>
      r.cells.map((c) => [cellKey(r.projectCode, c.day), { minutes: Math.round(Number(c.hours) * 60), note: c.note, rowVersion: c.rowVersion }] as const),
    ),
  )

/** "#/cells/3/hours" → 3: the cell of the save a problem points at. */
const cellIndex = (pointer: string | null | undefined) => {
  const match = /^#\/cells\/(\d+)/.exec(pointer ?? '')
  return match ? Number(match[1]) : null
}

/**
 * What was typed over the week the API gave: drafts, the undo history and the cells changed elsewhere (51906). The
 * week itself stays in TanStack Query; after a conflict it is read again and the drafts stay, so the person picks.
 */
export function useWeekSheet(week: GetWeekResponse | undefined, today: string) {
  const [drafts, setDrafts] = useState(new Map<string, Draft>())
  const [conflicts, setConflicts] = useState(new Set<string>())
  const [history, setHistory] = useState<{ key: string; prev: Draft | undefined }[]>([])
  const saved = savedOf(week)
  const rows = week?.rows ?? []

  const cell = (code: string, day: string): CellView => {
    const key = cellKey(code, day)
    const row = rows.find((r) => r.projectCode === code)
    const closed = row ? closedReason(row, day, today, week?.months ?? []) : null
    const s = saved.get(key)
    const draft = drafts.get(key)
    const note = draft?.note !== undefined ? draft.note || undefined : (s?.note ?? undefined)
    const base = { closed, note, minutes: s?.minutes ?? 0 }
    if (!draft) return { ...base, state: 'saved' }
    if (draft.minutes === null) return { ...base, text: draft.text, state: 'problem', problem: draft.problem }
    const typed = { ...base, minutes: draft.minutes, text: draft.text }
    if (conflicts.has(key)) return { ...typed, state: 'conflict', theirs: s?.minutes ?? 0 }
    if (draft.problem) return { ...typed, state: 'problem', problem: draft.problem }
    return { ...typed, state: 'changed' }
  }

  const setDraft = (key: string, next: Draft | undefined, remember = true) => {
    if (remember) setHistory((h) => [...h, { key, prev: drafts.get(key) }])
    setDrafts((d) => {
      const copy = new Map(d)
      if (next) copy.set(key, next)
      else copy.delete(key)
      return copy
    })
  }

  /** The draft, or nothing when it says what is saved (the number and the note), so it is no change. */
  const unlessSaved = (key: string, draft: Draft): Draft | undefined => {
    const s = saved.get(key)
    const sameNote = draft.note === undefined || draft.note === (s?.note ?? '')
    return draft.minutes === (s?.minutes ?? 0) && sameNote && !draft.problem && !conflicts.has(key) ? undefined : draft
  }

  function type(code: string, day: string, text: string) {
    const key = cellKey(code, day)
    const note = drafts.get(key)?.note // a new note stays while the number is typed
    const parsed = parseHours(text)
    if (!parsed.ok) return setDraft(key, { text, minutes: null, problem: parsed.reason, note })
    setDraft(key, unlessSaved(key, { text, minutes: parsed.minutes, note }))
  }

  /** A new note of a cell ('' none): a change like the hours, saved with them and taken back by Undo. */
  function annotate(code: string, day: string, note: string) {
    const key = cellKey(code, day)
    const draft = drafts.get(key) ?? { minutes: saved.get(key)?.minutes ?? 0 }
    setDraft(key, unlessSaved(key, { ...draft, note }))
  }

  /** Escape: the typed number goes back to the saved one; a new note stays. */
  function revert(code: string, day: string) {
    const key = cellKey(code, day)
    const note = drafts.get(key)?.note
    setDraft(key, note === undefined ? undefined : unlessSaved(key, { minutes: saved.get(key)?.minutes ?? 0, note }))
  }

  function undo() {
    const last = history.at(-1)
    if (!last) return
    setHistory((h) => h.slice(0, -1))
    setDraft(last.key, last.prev, false)
  }

  function clear() {
    setDrafts(new Map())
    setConflicts(new Set())
    setHistory([])
  }

  /** The changed cells as PUT /api/my/weeks/{day} takes them: the new note or the one the page read, and its version. */
  const keys = [...drafts.keys()]
  const toCells = (): SaveWeekCellInput[] =>
    keys.map((key) => {
      const [projectCode, day] = key.split('|')
      const s = saved.get(key)
      const draft = drafts.get(key)
      const note = draft?.note !== undefined ? draft.note || null : (s?.note ?? null)
      return { projectCode, day, hours: (draft?.minutes ?? 0) / 60, note, rowVersion: s?.rowVersion ?? null }
    })

  /** A refused save: each problem on its cell; 51906 marks a conflict. The problems that name no cell come back. */
  function refuse(problems: ApiProblem[]) {
    const general: ApiProblem[] = []
    const found = new Set<string>()
    const next = new Map(drafts)
    for (const p of problems) {
      const index = cellIndex(p.pointer)
      const key = index === null ? undefined : keys[index]
      if (!key) general.push(p)
      else if (p.number === 51906) found.add(key)
      else next.set(key, { ...(next.get(key) ?? { minutes: 0 }), problem: p.detail })
    }
    setDrafts(next)
    setConflicts(found)
    return general
  }

  function resolve(key: string, keep: 'mine' | 'theirs') {
    setConflicts((c) => new Set([...c].filter((k) => k !== key)))
    if (keep === 'theirs') setDraft(key, undefined, false)
  }

  return {
    cell,
    type,
    annotate,
    revert,
    undo,
    clear,
    toCells,
    refuse,
    resolve,
    changes: drafts.size,
    canUndo: history.length > 0,
    invalid: [...drafts.values()].some((d) => d.minutes === null),
    problems: [...drafts].filter(([, d]) => d.problem).map(([key, d]) => ({ key, text: d.problem ?? '' })),
    conflicts: [...conflicts].map((key) => ({ key, theirs: saved.get(key)?.minutes ?? 0, mine: drafts.get(key)?.minutes ?? 0 })),
  }
}
