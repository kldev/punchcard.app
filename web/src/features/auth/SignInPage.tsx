import { useEffect, useState, type FormEvent } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { getMeQueryKey, useSignIn } from '@/api/endpoints/auth/auth'
import { ApiError } from '@/api/mutator'
import { Field } from '@/components/common/Field'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { AuthHeading } from './AuthHeading'
import { AuthLayout } from './AuthLayout'
import { FormAlert } from './FormAlert'

/**
 * Sign-in. The API answers the same 401 for a wrong username, a wrong password, a blocked and a locked account (no hint
 * which accounts exist), so the page cannot tell a lock apart and names it as one possible reason.
 */
export function SignInPage() {
  const client = useQueryClient()
  const signIn = useSignIn<ApiError>()
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')

  useEffect(() => {
    document.title = 'Sign in · Punchcard'
  }, [])

  function submit(event: FormEvent) {
    event.preventDefault()
    signIn.mutate(
      { data: { username: username.trim(), password } },
      // GET /api/auth/me again: the gate then opens the app, or the "set your own password" page
      { onSuccess: () => void client.invalidateQueries({ queryKey: getMeQueryKey() }) },
    )
  }

  const error = signIn.error
  return (
    <AuthLayout>
      <AuthHeading
        eyebrow="Welcome back"
        title="Sign in"
        description="Your account comes from the owner of the company. There is no sign-up and no e-mail reset."
      />

      {error &&
        (error.status === 401 ? (
          <FormAlert>
            Wrong username or password. After several wrong tries in a row the account waits a while before it lets you in
            again; an owner can unlock it sooner.
          </FormAlert>
        ) : (
          <FormAlert>{error.message}</FormAlert>
        ))}

      <form onSubmit={submit} className="grid gap-4">
        <Field label="Username" htmlFor="si-user">
          <Input id="si-user" autoComplete="username" value={username} onChange={(e) => setUsername(e.target.value)} className="bg-card" />
        </Field>
        <Field label="Password" htmlFor="si-pass">
          <Input
            id="si-pass"
            type="password"
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            className="bg-card"
          />
        </Field>
        <Button type="submit" size="lg" disabled={!username.trim() || !password || signIn.isPending}>
          {signIn.isPending ? 'Signing in…' : 'Sign in'}
        </Button>
      </form>
      <p className="text-xs text-muted-foreground">
        Forgot the password? An owner sets a temporary one, and you choose your own at the next sign-in.
      </p>
    </AuthLayout>
  )
}
