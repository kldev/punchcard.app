import { expect, request, test } from '@playwright/test'
import { people, shot, signIn } from './people'

const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:8095'

test('an owner reads every sign-in attempt, also of an unknown username, and every change', async ({ page }) => {
  // an attempt with a username nobody has: the list shows it without the typed text
  const api = await request.newContext({ baseURL })
  await api.post('/api/auth/sign-in', { data: { username: `nobody.${Date.now().toString(36)}`, password: 'wrong-1' } })
  await api.dispose()

  await signIn(page, people.owner, undefined, '/audit')
  await expect(page.getByRole('heading', { name: 'Audit' })).toBeVisible()
  await expect(page.getByRole('row').nth(1)).toBeVisible()
  await shot(page, '21-audit')

  await page.getByLabel('Result').click()
  await page.getByRole('option', { name: 'Unknown user' }).click()
  const unknown = page.getByRole('row').filter({ hasText: 'Unknown user' })
  await expect(unknown.first()).toBeVisible()
  await expect(unknown.first()).toContainText('unknown user')

  // the change act-as.spec.ts saved as the employee (files run in order, one worker): under both names
  await page.getByRole('tab', { name: 'Changes' }).click()
  await expect(page).toHaveURL(/\/audit\?tab=changes$/)
  await page.getByLabel('Who').click()
  await page.getByRole('option', { name: people.employee, exact: true }).click()
  await expect(page.getByRole('row').filter({ hasText: 'acting as them' }).first()).toBeVisible()
  await shot(page, '21-audit-changes')
})

test('the audit is not in the menu of an employee and its address falls back to Today', async ({ page }) => {
  await signIn(page, people.employee, undefined, '/audit')
  await expect(page.getByRole('heading', { name: /^Good (morning|afternoon|evening), / })).toBeVisible()
  await expect(page).toHaveURL(/\/$/)
  await expect(page.getByRole('link', { name: 'Audit' })).toHaveCount(0)
})
