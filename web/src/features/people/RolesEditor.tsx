import { Switch } from '@/components/ui/switch'
import { roleLabel, roles as allRoles, type Role } from './people-data'

const what: Record<Role, string> = {
  employee: 'Records own hours and sends months. Everyone has it.',
  manager: 'Sees every project and report; plans projects and assignments.',
  owner: 'Everything a manager can, plus people, accounts, roles and the audit.',
}

/**
 * Role switches with the rules shown before saving (the API refuses the same): employee always stays (51056), nobody
 * changes their own roles (51303), the last active owner keeps the role (51905).
 */
export function RolesEditor({
  own,
  lastOwner,
  roles,
  onChange,
}: {
  own: boolean
  lastOwner: boolean
  roles: string[]
  onChange: (roles: string[]) => void
}) {
  return (
    <ul className="divide-y rounded-md border">
      {allRoles.map((role) => {
        const why =
          role === 'employee'
            ? 'Always on'
            : own
              ? 'You cannot change your own roles'
              : role === 'owner' && lastOwner
                ? 'The last owner cannot lose the role'
                : undefined
        return (
          <li key={role} className="flex items-start gap-3 px-3 py-2.5">
            <Switch
              id={`role-${role}`}
              checked={roles.includes(role)}
              disabled={why !== undefined}
              onCheckedChange={(on) => onChange(on ? [...roles, role] : roles.filter((r) => r !== role))}
              className="mt-0.5"
            />
            <label htmlFor={`role-${role}`} className="flex-1">
              <span className="block text-sm font-medium">{roleLabel[role]}</span>
              <span className="block text-xs text-muted-foreground">{what[role]}</span>
              {why && <span className="mt-0.5 block text-xs text-[#b86c06]">{why}</span>}
            </label>
          </li>
        )
      })}
    </ul>
  )
}
