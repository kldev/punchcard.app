import { useQueryClient } from '@tanstack/react-query'
import { CircleUserIcon, LogOutIcon } from 'lucide-react'
import { useSignOut } from '@/api/endpoints/auth/auth'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuGroup,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { navigate } from './router'
import { useSession } from './useSession'

const roleLabel: Record<string, string> = { employee: 'Employee', manager: 'Manager', owner: 'Owner' }

/** The signed-in person in the top bar: their roles as text (nothing is decided by them), My account, Sign out. */
export function AccountMenu() {
  const { me } = useSession()
  const client = useQueryClient()
  const signOut = useSignOut()
  const roles = me.roles.filter((r) => r !== 'employee').map((r) => roleLabel[r] ?? r)

  return (
    <DropdownMenu>
      <DropdownMenuTrigger
        aria-label="Account"
        className="flex items-center gap-2 rounded-md px-1.5 py-1 text-left outline-none hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring"
      >
        <Avatar className="size-8">
          <AvatarFallback className="bg-primary text-xs text-primary-foreground">{me.username.slice(0, 2).toUpperCase()}</AvatarFallback>
        </Avatar>
        <span className="hidden leading-tight md:block">
          <span className="block text-sm font-medium">{me.username}</span>
          <span className="block text-xs text-muted-foreground">{roles.length ? roles.join(' · ') : 'Employee'}</span>
        </span>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="w-60">
        <DropdownMenuGroup>
          <DropdownMenuLabel>Signed in as {me.username}</DropdownMenuLabel>
          <DropdownMenuItem onClick={() => navigate('/account')}>
            <CircleUserIcon /> My account
          </DropdownMenuItem>
        </DropdownMenuGroup>
        <DropdownMenuSeparator />
        <DropdownMenuItem
          // whatever the answer, the session is gone for this page: GET /api/auth/me again shows the sign-in
          onClick={() => signOut.mutate(undefined, { onSettled: () => void client.resetQueries() })}
        >
          <LogOutIcon /> Sign out
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
