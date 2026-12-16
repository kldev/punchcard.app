import { expect, test } from '@playwright/test'
import { people, shot, signIn } from './people'

test('a person reads who they are in the company and what they may do', async ({ page }) => {
  await signIn(page, people.supervisor, undefined, '/account')
  await expect(page.getByText('My account', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('Your people', { exact: true })).toBeVisible()
  await expect(page.getByText('nobody reports to you')).toBeHidden()
  await shot(page, '23-my-account')

  await page.getByRole('tab', { name: 'Permissions' }).click()
  await expect(page).toHaveURL(/tab=permissions/)
  await expect(page.getByRole('row', { name: /^Approvals Decide / })).toBeVisible()
  await shot(page, '29-my-permissions')
})

test('a person signs out another of their browsers and sees their sign-ins', async ({ page, browser }) => {
  const other = await browser.newContext()
  const otherPage = await other.newPage()
  await signIn(otherPage, people.employee)

  await signIn(page, people.employee, undefined, '/account?tab=security')
  await expect(page.getByText('this browser')).toBeVisible()
  await expect(page.getByRole('list', { name: 'Sign-in attempts' }).getByText('Signed in').first()).toBeVisible()
  const signOuts = page.getByRole('button', { name: /^Sign out / })
  const before = await signOuts.count()
  expect(before).toBeGreaterThan(0)
  await shot(page, '30-my-security')

  await signOuts.first().click()
  await expect(signOuts).toHaveCount(before - 1)
  await other.close()
})
