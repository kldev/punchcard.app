import { expect, test } from '@playwright/test'
import { password, people, shot, signIn } from './people'

test('a wrong password and an unknown username get the same answer', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
  await shot(page, '01-sign-in')

  await signIn(page, 'nobody.here', 'wrong-password-1')
  const alert = page.getByRole('alert')
  await expect(alert).toContainText('Wrong username or password')
  const unknown = await alert.innerText()

  await signIn(page, people.employee, 'wrong-password-1')
  await expect(alert).toHaveText(unknown)
  await shot(page, '02-sign-in-wrong')
})

test('signing in keeps the address, signing out shows the sign-in again', async ({ page }) => {
  await signIn(page, people.employee, password, '/months')
  await expect(page.getByRole('heading', { name: 'My months' })).toBeVisible()
  await expect(page).toHaveURL(/\/months$/)

  await expect(page.getByRole('button', { name: 'Account' })).toContainText('Elżbieta Masłowska')
  await page.getByRole('button', { name: 'Account' }).click()
  await expect(page.getByText(`Signed in as ${people.employee}`)).toBeVisible()
  await shot(page, '24-account-menu')
  await page.getByRole('menuitem', { name: 'Sign out' }).click()
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
})

test('a session that ended shows the sign-in, not an error', async ({ page, context }) => {
  await signIn(page, people.employee)
  await expect(page.getByRole('heading', { name: /^Good (morning|afternoon|evening), / })).toBeVisible()
  await context.clearCookies()
  await page.reload()
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
})

test('a temporary password opens nothing until the person sets their own', async ({ page }) => {
  const temporary = `Temp-${Date.now()}`
  const own = `Own-${Date.now()}x`

  // the owner gives the account a temporary password (PUT /api/accounts/{id}/password), from the signed-in page
  await signIn(page, people.owner)
  await expect(page.getByRole('heading', { name: /^Good (morning|afternoon|evening), / })).toBeVisible()
  const status = await page.evaluate(
    async ({ username, temporary }) => {
      const list = await (await fetch(`/api/accounts?Search=${encodeURIComponent(username)}`)).json()
      const account = list.content.find((a: { username: string }) => a.username === username)
      const reset = await fetch(`/api/accounts/${account.id}/password`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ password: temporary }),
      })
      return reset.status
    },
    { username: people.temporary, temporary },
  )
  expect(status).toBeLessThan(300)
  await page.context().clearCookies()

  await signIn(page, people.temporary, temporary, '/week')
  await expect(page.getByRole('heading', { name: 'Set your own password' })).toBeVisible()
  await page.getByLabel('Temporary password').fill(temporary)
  await page.getByLabel('New password').fill(own)
  await page.getByLabel('Type it again').fill(own)
  await expect(page.getByRole('button', { name: 'Save and continue' })).toBeEnabled()
  await shot(page, '03-first-password')
  await page.getByRole('button', { name: 'Save and continue' }).click()

  await expect(page.getByText(/^My week · week \d+$/)).toBeVisible()
  await expect(page).toHaveURL(/\/week$/)
})
