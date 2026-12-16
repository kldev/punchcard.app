import { useState, type FormEvent } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { getListMySessionsQueryKey, useChangePassword } from '@/api/endpoints/auth/auth'
import type { ApiError } from '@/api/mutator'
import { useSession } from '@/app/useSession'
import { Field } from '@/components/common/Field'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { FormAlert } from '@/features/auth/FormAlert'
import { PasswordChecklist } from '@/features/auth/PasswordChecklist'
import { passwordHints } from '@/features/auth/password-rules'

/** One's own password, with the current one; the other sessions end when it changes (PUT /api/auth/password). */
export function ChangePasswordCard() {
  const { me } = useSession()
  const client = useQueryClient()
  const change = useChangePassword<ApiError>()
  const [current, setCurrent] = useState('')
  const [password, setPassword] = useState('')
  const [repeat, setRepeat] = useState('')
  const hints = passwordHints(password, repeat, me.username)

  function submit(event: FormEvent) {
    event.preventDefault()
    change.mutate(
      { data: { currentPassword: current, newPassword: password } },
      {
        onSuccess: () => {
          toast.success('Password changed. Your other sessions ended.')
          setCurrent('')
          setPassword('')
          setRepeat('')
          void client.invalidateQueries({ queryKey: getListMySessionsQueryKey() })
        },
      },
    )
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Change password</CardTitle>
        <CardDescription>{me.actedBy ? 'Acting as somebody, nobody changes their password.' : 'Your other sessions end when it changes.'}</CardDescription>
      </CardHeader>
      <CardContent>
        <form onSubmit={submit} className="grid gap-3">
          {change.error && <FormAlert>{change.error.problems.length > 0 ? change.error.problems.map((p) => <p key={p.number}>{p.detail}</p>) : change.error.message}</FormAlert>}
          <Field label="Current password" htmlFor="pw-current">
            <Input id="pw-current" type="password" autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} disabled={!!me.actedBy} />
          </Field>
          <Field label="New password" htmlFor="pw-new">
            <Input id="pw-new" type="password" autoComplete="new-password" value={password} onChange={(e) => setPassword(e.target.value)} disabled={!!me.actedBy} />
          </Field>
          <Field label="Type it again" htmlFor="pw-repeat">
            <Input id="pw-repeat" type="password" autoComplete="new-password" value={repeat} onChange={(e) => setRepeat(e.target.value)} disabled={!!me.actedBy} />
          </Field>
          <PasswordChecklist items={hints} />
          <Button type="submit" disabled={!!me.actedBy || !current || !hints.every((h) => h.ok) || change.isPending}>
            Change password
          </Button>
        </form>
      </CardContent>
    </Card>
  )
}
