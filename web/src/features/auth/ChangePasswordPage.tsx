import { useEffect, useState, type FormEvent } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { getMeQueryKey, useChangePassword, useSignOut } from '@/api/endpoints/auth/auth'
import { ApiError } from '@/api/mutator'
import { Field } from '@/components/common/Field'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { AuthHeading } from './AuthHeading'
import { AuthLayout } from './AuthLayout'
import { FormAlert } from './FormAlert'
import { PasswordChecklist } from './PasswordChecklist'
import { passwordHints } from './password-rules'

/** Signed in with a temporary password: nothing else opens until the person sets their own. */
export function ChangePasswordPage({ username }: { username: string }) {
  const client = useQueryClient()
  const change = useChangePassword<ApiError>()
  const signOut = useSignOut()
  const [current, setCurrent] = useState('')
  const [password, setPassword] = useState('')
  const [repeat, setRepeat] = useState('')
  const hints = passwordHints(password, repeat, username)

  useEffect(() => {
    document.title = 'Set your password · Punchcard'
  }, [])

  function submit(event: FormEvent) {
    event.preventDefault()
    change.mutate(
      { data: { currentPassword: current, newPassword: password } },
      { onSuccess: () => void client.invalidateQueries({ queryKey: getMeQueryKey() }) },
    )
  }

  return (
    <AuthLayout>
      <AuthHeading
        eyebrow={`${username} · temporary password`}
        title="Set your own password"
        description="You signed in with a temporary password from the owner. Choose one only you know - then Punchcard opens."
      />
      {change.error && (
        <FormAlert>
          {change.error.problems.length > 0 ? change.error.problems.map((p) => <p key={p.number}>{p.detail}</p>) : change.error.message}
        </FormAlert>
      )}
      <form onSubmit={submit} className="grid gap-4">
        <Field label="Temporary password" htmlFor="cp-current">
          <Input
            id="cp-current"
            type="password"
            autoComplete="current-password"
            value={current}
            onChange={(e) => setCurrent(e.target.value)}
            className="bg-card"
          />
        </Field>
        <Field label="New password" htmlFor="cp-new">
          <Input id="cp-new" type="password" autoComplete="new-password" value={password} onChange={(e) => setPassword(e.target.value)} className="bg-card" />
        </Field>
        <Field label="Type it again" htmlFor="cp-repeat">
          <Input id="cp-repeat" type="password" autoComplete="new-password" value={repeat} onChange={(e) => setRepeat(e.target.value)} className="bg-card" />
        </Field>
        <PasswordChecklist items={hints} />
        <Button type="submit" size="lg" disabled={!current || !hints.every((h) => h.ok) || change.isPending}>
          Save and continue
        </Button>
      </form>
      <Button variant="link" className="justify-self-start px-0" onClick={() => signOut.mutate(undefined, { onSettled: () => void client.resetQueries() })}>
        Sign out instead
      </Button>
    </AuthLayout>
  )
}
