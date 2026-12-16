import { expect, test } from '@playwright/test'
import { people, shot, signIn } from './people'

test('an employee starts on Today: their week, their months and their projects', async ({ page }) => {
  await signIn(page, people.employee)
  await expect(page.getByRole('heading', { name: /^Good (morning|afternoon|evening), / })).toBeVisible()
  await expect(page.getByRole('list', { name: 'Hours per day' }).getByRole('listitem')).toHaveCount(7)
  await expect(page.getByText('My months', { exact: true }).last()).toBeVisible()
  await expect(page.getByText('My projects', { exact: true })).toBeVisible()
  await expect(page.getByText('Nothing - other people decide on your months.')).toBeVisible()
  await expect(page.getByText('A month covers all your projects; your supervisor, Szymon Frączek, approves it as a whole.')).toBeVisible()
  await shot(page, '26-today')

  await page.getByRole('link', { name: 'Open my week' }).click()
  await expect(page).toHaveURL(/\/week$/)
})

test('an owner sees what waits for them: active projects nobody is on', async ({ page }) => {
  await signIn(page, people.owner)
  const waiting = page.getByText(/^\d+ active projects? (has|have) nobody$/)
  await expect(waiting).toBeVisible()
  await shot(page, '27-today-owner')
  await waiting.click()
  await expect(page).toHaveURL(/\/reports\?tab=without/)
  await expect(page.getByRole('columnheader', { name: 'Nobody since' })).toBeVisible()
})
