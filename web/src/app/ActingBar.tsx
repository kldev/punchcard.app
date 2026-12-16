import { useQueryClient } from '@tanstack/react-query'
import { UserRoundCogIcon } from 'lucide-react'
import { useEndActAs } from '@/api/endpoints/auth/auth'
import { Button } from '@/components/ui/button'
import { showError } from '@/lib/errors'
import { useSession } from './useSession'

/**
 * An owner acting as somebody (GET /api/auth/me gives actedBy): an amber band over the whole page, so nobody forgets
 * whose hours they type. Acting starts on the card of an account in People (features/people/ActAsButton.tsx); it
 * ends here.
 */
export function ActingBar() {
  const { me } = useSession()
  const client = useQueryClient()
  const end = useEndActAs()
  if (!me.actedBy) return null

  return (
    <div role="status" className="flex flex-wrap items-center gap-x-3 gap-y-1 bg-signal px-4 py-2 text-sm text-signal-foreground">
      <UserRoundCogIcon className="size-4 shrink-0" />
      <span>
        You act as <b>{me.username}</b>, signed in as <b>{me.actedBy.username}</b>. Every change is recorded under both names.
      </span>
      <Button
        size="sm"
        variant="outline"
        className="ml-auto border-signal-foreground/30 bg-transparent hover:bg-signal-foreground/10"
        disabled={end.isPending}
        onClick={() => end.mutate(undefined, { onSuccess: () => void client.resetQueries(), onError: showError })}
      >
        Stop acting
      </Button>
    </div>
  )
}
