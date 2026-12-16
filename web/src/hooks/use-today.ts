import { useState } from 'react'
import { toIsoDate } from '@/lib/format'

/** Today as "2026-10-09", read once per component (no new Date() in render). */
export function useToday() {
  const [today] = useState(() => toIsoDate(new Date()))
  return today
}
