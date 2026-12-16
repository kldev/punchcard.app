import { createContext, useContext } from 'react'
import type { MeResponse } from '@/api/models'

/** Capability codes of GET /api/auth/me (src/Punchcard.Api/Common/Capabilities.cs, docs/domain-library.md). */
export type Capability =
  | 'record_own_hours'
  | 'read_all_hours'
  | 'read_people'
  | 'manage_projects'
  | 'manage_assignments'
  | 'open_project_reports'
  | 'manage_people'
  | 'manage_accounts'
  | 'act_as_employee'
  | 'decide_without_supervisor'
  | 'reopen_month'

/** The signed-in person as the page uses it: what the API said, and `can` over its capabilities. */
export interface Session {
  me: MeResponse
  can: (capability: Capability) => boolean
}

export const sessionOf = (me: MeResponse): Session => ({ me, can: (c) => me.capabilities.includes(c) })

export const SessionContext = createContext<Session | null>(null)

/** The signed-in person; only inside SessionGate, which renders the app only when somebody is signed in. */
export function useSession() {
  const session = useContext(SessionContext)
  if (!session) throw new Error('useSession outside SessionGate')
  return session
}
