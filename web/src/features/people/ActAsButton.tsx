import { useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { UserRoundCogIcon } from 'lucide-react'
import { useActAs } from '@/api/endpoints/auth/auth'
import { navigate } from '@/app/router'
import { useSession } from '@/app/useSession'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { showError } from '@/lib/errors'

/**
 * An owner acts as another account (POST /api/auth/act-as) from the next request on: asked first, then every query is
 * read again as that account and the page opens Today, under the amber bar of ActingBar. Shown only to who may act
 * (act_as_employee), never for one's own account, and not while already acting as somebody.
 */
export function ActAsButton({ accountId, username, name, own }: { accountId: number; username: string; name: string; own: boolean }) {
  const { me, can } = useSession()
  const client = useQueryClient()
  const actAs = useActAs()
  const [asking, setAsking] = useState(false)
  if (own || !can('act_as_employee') || me.actedBy) return null

  function start() {
    actAs.mutate(
      { data: { accountId } },
      {
        onSuccess: () => {
          setAsking(false)
          navigate('/')
          void client.resetQueries()
        },
        onError: showError,
      },
    )
  }

  return (
    <>
      <Button type="button" size="sm" variant="outline" onClick={() => setAsking(true)}>
        <UserRoundCogIcon /> Act as {username}
      </Button>
      <Dialog open={asking} onOpenChange={(o) => !o && setAsking(false)}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>Act as {name}?</DialogTitle>
            <DialogDescription>
              You see the app as <b>{username}</b> sees it, with their roles, until you stop acting. Every change is recorded
              under both names: theirs and yours.
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setAsking(false)}>
              Cancel
            </Button>
            <Button onClick={start} disabled={actAs.isPending}>
              <UserRoundCogIcon /> Act as {username}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  )
}
