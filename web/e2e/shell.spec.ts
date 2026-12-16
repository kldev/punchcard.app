import { expect, test } from '@playwright/test'
import { menuOf, people, shot, signIn } from './people'

// What each person sees comes from capabilities and hasPeople of GET /api/auth/me (src/app/sections.ts).
const seen = {
  employee: ['Today', 'My week', 'My months', 'Reports'],
  supervisor: ['Today', 'My week', 'My months', 'Approvals', 'Reports'],
  manager: ['Today', 'My week', 'My months', 'Approvals', 'Projects', 'Reports'], // leads people in the scenario
  owner: ['Today', 'My week', 'My months', 'Approvals', 'Projects', 'Reports', 'People and accounts', 'Audit'],
}

for (const [who, sections] of Object.entries(seen)) {
  test(`${who} sees their sections and no others`, async ({ page }) => {
    await signIn(page, people[who as keyof typeof seen])
    await expect(page.getByRole('heading', { name: /^Good (morning|afternoon|evening), / })).toBeVisible()
    expect(await menuOf(page)).toEqual(sections)
    await shot(page, `40-menu-${who}`)
  })
}

test('an address the person may not open falls back to Today', async ({ page }) => {
  await signIn(page, people.employee, undefined, '/people')
  await expect(page.getByRole('heading', { name: /^Good (morning|afternoon|evening), / })).toBeVisible()
  await expect(page).toHaveURL(/\/$/)
})

test('a refresh on /projects stays on /projects, links move without reloading', async ({ page }) => {
  await signIn(page, people.manager, undefined, '/projects')
  await expect(page.getByRole('heading', { name: 'Projects' })).toBeVisible()
  await page.reload()
  await expect(page.getByRole('heading', { name: 'Projects' })).toBeVisible()
  await expect(page).toHaveURL(/\/projects$/)

  await page.evaluate(() => ((window as unknown as { marker: number }).marker = 1))
  await page.getByRole('link', { name: 'Reports' }).click()
  await expect(page.getByRole('heading', { name: 'Reports' })).toBeVisible()
  expect(await page.evaluate(() => (window as unknown as { marker?: number }).marker)).toBe(1)
  await page.goBack()
  await expect(page.getByRole('heading', { name: 'Projects' })).toBeVisible()
})

test('on a narrow screen the menu opens as a sheet and closes on a move', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 })
  await signIn(page, people.employee)
  await expect(page.getByRole('heading', { name: /^Good (morning|afternoon|evening), / })).toBeVisible()
  await expect(page.getByRole('link', { name: 'My week', exact: true })).toBeHidden()
  await page.getByRole('button', { name: 'Toggle Sidebar' }).click()
  await expect(page.getByRole('link', { name: 'My week', exact: true })).toBeVisible()
  await shot(page, '25-narrow-menu')
  await page.getByRole('link', { name: 'My week', exact: true }).click()
  await expect(page.getByText(/^My week · week \d+$/)).toBeVisible()
  await expect(page.getByRole('link', { name: 'My week', exact: true })).toBeHidden()
})
