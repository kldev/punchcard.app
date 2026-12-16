import { expect, test } from '@playwright/test'
import { people, shot, signIn } from './people'

test('a manager creates a project, starts it, assigns a person, ends the assignment and closes the project', async ({ page }) => {
  const code = `E2E-${Date.now().toString(36).toUpperCase()}`
  const name = `Test project ${code}`

  await signIn(page, people.manager, undefined, '/projects')
  await expect(page.getByRole('heading', { name: 'Projects', exact: true })).toBeVisible()
  await expect(page.getByRole('row', { name: /: open$/ }).first()).toBeVisible()
  await shot(page, '13-projects')

  await page.getByRole('button', { name: 'New project' }).click()
  const card = page.getByRole('dialog')
  await card.getByLabel('Code').fill(code.toLowerCase())
  await expect(card.getByLabel('Code')).toHaveValue(code)
  await card.getByLabel('Name').fill(name)
  await card.getByLabel('Planned hours').fill('120')
  await card.getByRole('button', { name: 'Create project' }).click()
  await expect(page.getByText(`${code} created as planned.`, { exact: false })).toBeVisible()

  const row = page.getByRole('row', { name: `${code} ${name}: open` })
  await expect(row).toContainText('Planned')
  await row.click()
  await card.getByRole('combobox', { name: 'Status' }).click()
  await page.getByRole('option', { name: 'Active' }).click()
  await card.getByRole('button', { name: 'Save project' }).click()
  await expect(page.getByText(`${code} saved.`)).toBeVisible()
  await expect(row).toContainText('Active')
  await expect(row).toContainText('nobody')

  await row.click()
  await card.getByRole('combobox', { name: 'Assign a person' }).click()
  await page.getByRole('option', { name: 'Elżbieta Masłowska' }).click()
  await card.getByRole('button', { name: 'Assign' }).click()
  await expect(page.getByText(/^Elżbieta Masłowska assigned to /)).toBeVisible()
  const assignment = card.getByRole('row', { name: /Elżbieta Masłowska/ })
  await expect(assignment).toBeVisible()
  await shot(page, '14-project-dialog')

  await assignment.getByRole('button', { name: 'End today' }).click()
  await expect(page.getByText("Elżbieta Masłowska's assignment ends today.")).toBeVisible()
  await expect(assignment.getByRole('button')).toHaveCount(0)

  await card.getByRole('button', { name: 'Close project' }).click()
  await expect(page.getByText(`${code} closed; its assignments ended.`)).toBeVisible()
  await expect(row).toContainText('Closed')
})
