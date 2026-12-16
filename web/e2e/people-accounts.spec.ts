import { expect, test } from '@playwright/test'
import { openPerson, people, shot, signIn } from './people'

test('a new employee gets an account, a role and a temporary password, then is blocked and unblocked', async ({ page }) => {
  const stamp = Date.now().toString(36)
  const name = `Testa Nowak ${stamp}`
  const username = `testa.nowak.${stamp}`

  await signIn(page, people.owner, undefined, '/people')
  await expect(page.getByRole('heading', { name: 'People and accounts' })).toBeVisible()
  await expect(page.getByRole('row', { name: /: open$/ }).first()).toBeVisible()
  await shot(page, '18-people')

  await page.getByRole('button', { name: 'New employee' }).click()
  await page.getByLabel('Name').fill(name)
  // the supervisor is suggested by the API: typing part of the name finds them
  await page.getByLabel('Supervisor').fill('kaczmar')
  await page.getByRole('option', { name: /^Wawrzyniec Kaczmarski/ }).click()
  await expect(page.getByLabel('Supervisor')).toHaveValue('Wawrzyniec Kaczmarski')
  await page.getByRole('button', { name: 'Add employee' }).click()
  await expect(page.getByText(`${name} added.`)).toBeVisible()

  // the search asks the API, so anybody is found whatever slice is loaded
  await page.getByLabel('Search people').fill(stamp)
  await expect(page.getByRole('row', { name: `${name}: open` })).toContainText('Wawrzyniec Kaczmarski')
  await page.getByRole('row', { name: `${name}: open` }).click()
  const card = page.getByRole('dialog')
  await expect(card.getByText(`${name} has no account yet`)).toBeVisible()
  await expect(card.getByLabel('Username')).toHaveValue(username)
  await card.getByRole('button', { name: 'Create account' }).click()

  const shown = page.getByRole('dialog', { name: `Temporary password for ${username}` })
  await expect(shown).toBeVisible()
  const temporary = (await shown.locator('code').innerText()).trim()
  expect(temporary).toMatch(/^[a-z0-9]{4}(-[a-z0-9]{4}){3}$/)
  await shot(page, '20-temporary-password')
  await shown.getByRole('button', { name: 'Done' }).click()

  // the card stays open and shows the new account
  await expect(card.getByText('Must change password')).toBeVisible()
  await card.getByRole('switch', { name: /Manager/ }).click()
  await shot(page, '19-person')
  await card.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByText(`${name} saved.`)).toBeVisible()
  await expect(page.getByRole('row', { name: `${name}: open` }).getByRole('cell', { name: 'Manager' })).toBeVisible()

  await page.getByRole('row', { name: `${name}: open` }).click()
  await card.getByRole('button', { name: 'Block account' }).click()
  await expect(card.getByText('Blocked', { exact: true })).toBeVisible()
  await card.getByRole('button', { name: 'Unblock account' }).click()
  await expect(card.getByText('Must change password')).toBeVisible()
  await page.keyboard.press('Escape')

  await page.context().clearCookies()
  await signIn(page, username, temporary)
  await expect(page.getByRole('heading', { name: 'Set your own password' })).toBeVisible()
})

test('the owner cannot change their own roles nor block themself', async ({ page }) => {
  await signIn(page, people.owner, undefined, '/people')
  await openPerson(page, people.owner)
  const card = page.getByRole('dialog')
  await expect(card.getByText('You cannot change your own roles').first()).toBeVisible()
  await expect(card.getByRole('switch', { name: /Owner/ })).toBeDisabled()
  await expect(card.getByRole('button', { name: 'Block account' })).toHaveCount(0)
})
