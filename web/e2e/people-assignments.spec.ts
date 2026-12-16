import { expect, test } from '@playwright/test'
import { openPerson, people, shot, signIn } from './people'

// Malwina Kolasa (scenario software-house): on INT-01 and PRJ-03 now, PRJ-08 from January, PRJ-06 (closed) and PRJ-07
// ended. Nobody else in the e2e tests uses her.
const person = { username: 'malwina.kolasa', name: 'Malwina Kolasa' }

test("a person's card lists their assignments: one ends today, one not started yet is deleted", async ({ page }) => {
  await signIn(page, people.owner, undefined, '/people')
  await openPerson(page, person.username)
  const card = page.getByRole('dialog')
  const assignments = card.getByRole('table', { name: 'Assignments' })
  const row = (code: string) => assignments.getByRole('row').filter({ hasText: code })

  await expect(assignments.getByRole('row')).toHaveCount(6) // the header and five
  // ended ones, and the closed project's, cannot change
  await expect(row('PRJ-06')).toContainText('ended')
  await expect(row('PRJ-06').getByRole('button')).toHaveCount(0)
  await expect(row('PRJ-07').getByRole('button')).toHaveCount(0)
  await expect(row('PRJ-08')).toContainText('starts later')
  // a date of another year carries the year (INT-01 from February 2025)
  await expect(row('INT-01')).toContainText(/\d{1,2} [A-Z][a-z]{2} 20\d\d – open/)
  await assignments.scrollIntoViewIfNeeded()
  await shot(page, '19-person-assignments')

  await card.getByRole('button', { name: 'End today: PRJ-03' }).click()
  await expect(page.getByText(`${person.name}'s PRJ-03 assignment ends today.`)).toBeVisible()
  await expect(row('PRJ-03').getByRole('button')).toHaveCount(0)
  await expect(row('PRJ-03')).not.toContainText('open')

  await card.getByRole('button', { name: 'Delete: PRJ-08' }).click()
  await expect(page.getByText(`${person.name}'s PRJ-08 assignment deleted.`)).toBeVisible()
  await expect(row('PRJ-08')).toHaveCount(0)
})
