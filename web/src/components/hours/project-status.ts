/** The project statuses of the API (docs/domain-library.md, Project status) and how they read. */
export const projectStatuses = ['planned', 'active', 'on_hold', 'closed'] as const
export type ProjectStatus = (typeof projectStatuses)[number]

const labels: Record<ProjectStatus, string> = { active: 'Active', planned: 'Planned', on_hold: 'On hold', closed: 'Closed' }

export const projectStatusLabel = (s: string) => labels[s as ProjectStatus] ?? s

/**
 * Where a project may go from its status (the diagram in docs/domain-library.md; the API refuses the rest with 51903).
 * Closing is its own action, explained before it happens.
 */
export const nextStatuses: Record<ProjectStatus, ProjectStatus[]> = {
  planned: ['active'],
  active: ['on_hold'],
  on_hold: ['active'],
  closed: [],
}
