import type { LucideIcon } from 'lucide-react'
import {
  BarChart3Icon,
  CalendarCheckIcon,
  CircleUserIcon,
  ClipboardCheckIcon,
  FolderKanbanIcon,
  HouseIcon,
  ScrollTextIcon,
  TableIcon,
  UsersIcon,
} from 'lucide-react'
import type { Session } from './useSession'

export type SectionId = 'home' | 'week' | 'months' | 'approvals' | 'projects' | 'reports' | 'accounts' | 'audit' | 'profile'

export interface Section {
  id: SectionId
  /** The address of the screen: plain paths, the API serves index.html for each. */
  path: string
  label: string
  icon: LucideIcon
  /** 'Account' is not in the menu - reached from the person in the top bar. */
  group: 'My work' | 'Team' | 'Projects' | 'Company' | 'Account'
  description: string
  /** Who gets the screen: from capabilities and hasPeople of GET /api/auth/me, never from roles (docs/frontend.md). */
  visible: (session: Session) => boolean
}

export const sections: Section[] = [
  {
    id: 'home',
    path: '/',
    label: 'Today',
    icon: HouseIcon,
    group: 'My work',
    description: 'What needs you today: your week, your months and what waits for your decision.',
    visible: () => true,
  },
  {
    id: 'week',
    path: '/week',
    label: 'My week',
    icon: TableIcon,
    group: 'My work',
    description: 'Hours on your projects, day by day; typed like a spreadsheet and saved at once.',
    visible: (s) => s.can('record_own_hours'),
  },
  {
    id: 'months',
    path: '/months',
    label: 'My months',
    icon: CalendarCheckIcon,
    group: 'My work',
    description: 'Send a month for approval and talk it over with your supervisor.',
    visible: (s) => s.can('record_own_hours'),
  },
  {
    id: 'approvals',
    path: '/approvals',
    label: 'Approvals',
    icon: ClipboardCheckIcon,
    group: 'Team',
    description: 'Months your people sent: approve them or return them with a comment.',
    visible: (s) => s.me.hasPeople || s.can('decide_without_supervisor'),
  },
  {
    id: 'projects',
    path: '/projects',
    label: 'Projects',
    icon: FolderKanbanIcon,
    group: 'Projects',
    description: 'Projects, their dates and plan, and who is assigned to what and when.',
    visible: (s) => s.can('manage_projects') || s.can('manage_assignments'),
  },
  {
    id: 'reports',
    path: '/reports',
    label: 'Reports',
    icon: BarChart3Icon,
    group: 'Projects',
    description: 'Where the time went: projects, people and weeks - approved and not yet.',
    visible: () => true,
  },
  {
    id: 'accounts',
    path: '/people',
    label: 'People and accounts',
    icon: UsersIcon,
    group: 'Company',
    description: 'Employees, their supervisors, accounts, roles and passwords.',
    visible: (s) => s.can('manage_people') || s.can('manage_accounts'),
  },
  {
    id: 'audit',
    path: '/audit',
    label: 'Audit',
    icon: ScrollTextIcon,
    group: 'Company',
    description: 'Every sign-in attempt and every change, with who did it and when.',
    visible: (s) => s.can('manage_accounts'),
  },
  {
    id: 'profile',
    path: '/account',
    label: 'My account',
    icon: CircleUserIcon,
    group: 'Account',
    description: 'Your account, password and sessions.',
    visible: () => true,
  },
]

export const sectionGroups = ['My work', 'Team', 'Projects', 'Company'] as const

/** The section of an address; undefined for an address the page does not know. */
export const sectionAt = (pathname: string) => sections.find((s) => s.path === (pathname.replace(/\/+$/, '') || '/'))
