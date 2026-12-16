import { useState } from 'react'
import { UserPlusIcon } from 'lucide-react'
import { useCreateAccount } from '@/api/endpoints/accounts/accounts'
import { Field } from '@/components/common/Field'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { fieldError, showError } from '@/lib/errors'
import { temporaryPassword, usePeopleChanged } from './people-data'

/** "Jan Kowalski" → "jan.kowalski": a first guess the owner may change; the API keeps usernames in lower case. */
const usernameOf = (name: string) =>
  name
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/ł/g, 'l')
    .toLowerCase()
    .trim()
    .replace(/[^a-z0-9]+/g, '.')
    .replace(/^\.|\.$/g, '')

/** A person without an account: a username and Create account, which gives a temporary password to pass on. */
export function NoAccountPanel({
  employeeId,
  name,
  onPassword,
}: {
  employeeId: number
  name: string
  onPassword: (shown: { username: string; password: string }) => void
}) {
  const [username, setUsername] = useState(usernameOf(name))
  const create = useCreateAccount()
  const changed = usePeopleChanged()

  function submit() {
    const password = temporaryPassword()
    create.mutate(
      { data: { employeeId, username: username.trim(), password } },
      {
        onSuccess: async (account) => {
          await changed()
          onPassword({ username: account.username, password })
        },
        onError: (error) => !fieldError(error, '#/username') && showError(error),
      },
    )
  }

  return (
    <div className="space-y-3 rounded-lg border border-dashed p-4">
      <p className="text-sm">{name} has no account yet, so cannot sign in.</p>
      <Field label="Username" htmlFor="pe-user" hint="3 to 32 characters; letters, digits, dot and dash." error={fieldError(create.error, '#/username')}>
        <Input id="pe-user" value={username} onChange={(e) => setUsername(e.target.value)} className="font-mono" />
      </Field>
      <Button type="button" size="sm" onClick={submit} disabled={username.trim().length < 3 || create.isPending}>
        <UserPlusIcon /> Create account
      </Button>
    </div>
  )
}
