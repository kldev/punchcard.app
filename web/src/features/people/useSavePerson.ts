import { useState } from 'react'
import { toast } from 'sonner'
import { useAddAccountRole, useRemoveAccountRole } from '@/api/endpoints/accounts/accounts'
import { useChangeEmployment, useChangeSupervisor, useCreateEmployee, useRenameEmployee } from '@/api/endpoints/employees/employees'
import { showError } from '@/lib/errors'
import { usePeopleChanged, type Person } from './people-data'

export interface PersonForm {
  name: string
  /** An employee id, or '' for nobody (an owner approves). */
  supervisor: string
  from: string
  /** '' = open end. */
  to: string
  /** null: untouched, the account's roles stay as they are. */
  roles: string[] | null
}

/**
 * Saves the card: a new employee, or only what changed of one that exists, each through its own endpoint (name,
 * supervisor, employment, every role added or taken), one after another. The first refusal stops the rest and shows;
 * what was saved before it stays, and the list is read again either way.
 */
export function useSavePerson(person: Person | null) {
  const create = useCreateEmployee()
  const rename = useRenameEmployee()
  const supervisor = useChangeSupervisor()
  const employment = useChangeEmployment()
  const addRole = useAddAccountRole()
  const removeRole = useRemoveAccountRole()
  const changed = usePeopleChanged()
  const [busy, setBusy] = useState(false)

  async function save(form: PersonForm) {
    const supervisorId = form.supervisor === '' ? null : Number(form.supervisor)
    const employedTo = form.to === '' ? null : form.to
    setBusy(true)
    try {
      if (!person) {
        await create.mutateAsync({ data: { name: form.name.trim(), employedFrom: form.from, employedTo, supervisorId } })
        toast.success(`${form.name.trim()} added. Open their row to give them an account.`)
        return true
      }
      const e = person.employee
      const id = Number(e.id)
      if (form.name.trim() !== e.name) await rename.mutateAsync({ id, data: { name: form.name.trim() } })
      if (supervisorId !== (e.supervisorId === null ? null : Number(e.supervisorId))) await supervisor.mutateAsync({ id, data: { supervisorId } })
      if (form.from !== e.employedFrom || employedTo !== e.employedTo) await employment.mutateAsync({ id, data: { employedFrom: form.from, employedTo } })
      const account = person.account
      if (account && form.roles) {
        const before = account.roles
        for (const role of form.roles.filter((r) => !before.includes(r))) await addRole.mutateAsync({ id: Number(account.id), role })
        for (const role of before.filter((r) => !form.roles?.includes(r))) await removeRole.mutateAsync({ id: Number(account.id), role })
      }
      toast.success(`${form.name.trim()} saved.`)
      return true
    } catch (error) {
      showError(error)
      return false
    } finally {
      await changed()
      setBusy(false)
    }
  }

  return { save, busy }
}
