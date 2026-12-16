import { expect, test } from '@playwright/test'
import { menuOf, people, shot, signIn } from './people'

const ownerMenu = ['Today', 'My week', 'My months', 'Approvals', 'Projects', 'Reports', 'People and accounts', 'Audit']
const employeeMenu = ['Today', 'My week', 'My months', 'Reports']

test('an owner acts as an employee from the card in People, saves an hour as them and stops acting', async ({ page }) => {
  await signIn(page, people.owner, undefined, '/people')
  await page.getByLabel('Search people').fill(people.employee)
  await page.getByRole('row', { name: /: open$/ }).first().click()
  const card = page.getByRole('dialog')
  await card.getByRole('button', { name: `Act as ${people.employee}` }).click()

  const ask = page.getByRole('dialog', { name: /^Act as .+\?$/ })
  await expect(ask.getByText('Every change is recorded under both names')).toBeVisible()
  await ask.getByRole('button', { name: `Act as ${people.employee}` }).click()

  // Today as the employee, under the amber bar that names both accounts
  const bar = page.getByRole('status').filter({ hasText: 'You act as' })
  await expect(bar).toContainText(`You act as ${people.employee}, signed in as ${people.owner}.`)
  await expect(page).toHaveURL(/\/$/)
  await expect(page.getByRole('heading', { name: /^Good (morning|afternoon|evening), / })).toBeVisible()
  expect(await menuOf(page)).toEqual(employeeMenu)
  await shot(page, '41-acting-as')

  // an hour saved in their week, then the cell set back, so other tests read the scenario as it was
  await page.getByRole('link', { name: 'My week', exact: true }).click()
  const cell = page.locator('input[data-cell]').first()
  await expect(cell).toBeVisible()
  const before = await cell.inputValue()
  await cell.fill(before === '1:00' ? '2:00' : '1:00')
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByText('Saved 1 cell.')).toBeVisible()
  await cell.fill(before)
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByText('Saved 1 cell.')).toBeVisible()

  await bar.getByRole('button', { name: 'Stop acting' }).click()
  await expect(bar).toBeHidden()
  expect(await menuOf(page)).toEqual(ownerMenu)
})

test('an owner has no Act as on their own account', async ({ page }) => {
  await signIn(page, people.owner, undefined, '/people')
  await page.getByLabel('Search people').fill(people.owner)
  await page.getByRole('row', { name: /: open$/ }).first().click()
  const card = page.getByRole('dialog')
  await expect(card.getByText('Your own password you change in your account menu')).toBeVisible()
  await expect(card.getByRole('button', { name: /^Act as / })).toHaveCount(0)
})
