import type { Session } from '@/app/useSession'

export type Level = 'Decide' | 'Edit' | 'View' | 'Own only' | 'None'

/**
 * What the signed-in person may do on each screen, and why - from the capabilities of GET /api/auth/me and whether
 * somebody reports to them (docs/domain-library.md, the table of capabilities). The API decides; this only explains.
 */
export function accessOf({ me, can }: Session): { screen: string; level: Level; why: string }[] {
  const people = me.hasPeople
  const withoutSupervisor = can('decide_without_supervisor')
  return [
    {
      screen: 'My week and months',
      level: can('record_own_hours') ? 'Edit' : 'None',
      why: can('record_own_hours') ? 'Your own hours, until the month is sent.' : 'This account records no hours.',
    },
    {
      screen: 'Approvals',
      level: people || withoutSupervisor ? 'Decide' : 'None',
      why: people
        ? 'People report to you - not a role, it follows from who your people are.'
        : withoutSupervisor
          ? 'Owners approve the months of people without a supervisor.'
          : 'Nobody reports to you.',
    },
    {
      screen: 'Projects and assignments',
      level: can('manage_projects') || can('manage_assignments') ? 'Edit' : 'None',
      why: can('manage_projects') ? 'Plan projects, their dates and who works on them.' : 'Managers and owners plan projects.',
    },
    {
      screen: 'Reports',
      level: can('open_project_reports') ? 'View' : 'Own only',
      why: can('open_project_reports') ? 'Every project and person.' : people ? 'Your hours, and the week of your people.' : 'Your own hours only.',
    },
    {
      screen: 'People, accounts and roles',
      level: can('manage_accounts') || can('manage_people') ? 'Edit' : 'None',
      why: can('manage_accounts') ? 'Except your own roles and status - another owner changes those.' : 'Owners only.',
    },
    { screen: 'Audit', level: can('manage_accounts') ? 'View' : 'None', why: can('manage_accounts') ? 'Read-only - the database writes it.' : 'Owners only.' },
    {
      screen: 'Act as somebody',
      level: can('act_as_employee') ? 'Edit' : 'None',
      why: can('act_as_employee') ? 'See and do what another person does; every change is recorded under both names.' : 'Owners only.',
    },
  ]
}
