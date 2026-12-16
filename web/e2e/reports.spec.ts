import { readFileSync } from 'node:fs'
import { expect, test } from '@playwright/test'
import { people, shot, signIn } from './people'

test('a manager reads all projects, one project by person and week, a CSV file, projects without people and the week', async ({ page }) => {
  await signIn(page, people.manager, undefined, '/reports')
  await expect(page.getByRole('tab', { name: 'All projects' })).toHaveAttribute('aria-selected', 'true')
  await expect(page.getByText('Hours in period')).toBeVisible()
  await expect(page.getByRole('list').getByText('PRJ-01')).toBeVisible()
  await shot(page, '15-report-all-projects')

  const download = page.waitForEvent('download')
  await page.getByRole('link', { name: 'Export CSV' }).click()
  const file = await download
  expect(file.suggestedFilename()).toMatch(/^projects_\d{4}-\d{2}-\d{2}_\d{4}-\d{2}-\d{2}\.csv$/)
  expect(readFileSync(await file.path(), 'utf8').split('\n')[0].toLowerCase()).toContain('code')

  await page.getByRole('button', { name: 'Table' }).click()
  await page.getByRole('row', { name: /^PRJ-01 .*: open$/ }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog.getByRole('heading', { name: /^PRJ-01 / })).toBeVisible()
  await expect(dialog.getByRole('columnheader', { name: /^week of / }).first()).toBeVisible()
  await page.keyboard.press('Escape')

  await page.getByRole('tab', { name: 'Projects without people' }).click()
  await expect(page).toHaveURL(/tab=without/)
  await expect(page.getByRole('columnheader', { name: 'Nobody since' })).toBeVisible()
  await shot(page, '16-report-without-people')

  await page.getByRole('tab', { name: 'Week' }).click()
  await expect(page.getByRole('columnheader', { name: /^Person · week \d+$/ })).toBeVisible()
  await expect(page.getByRole('row').nth(1)).toBeVisible()
  // the status of each person's month of the Sunday
  await expect(page.getByRole('columnheader', { name: /^Month of [A-Z][a-z]{2}$/ })).toBeVisible()
  await expect(page.getByRole('row').nth(1)).toContainText(/(Draft|Sent|Approved|Returned)$/)
  await shot(page, '17-report-week')
  const url = page.url()
  await page.getByRole('button', { name: 'Previous week' }).click()
  await expect(page).not.toHaveURL(url)
  await page.reload()
  await expect(page.getByRole('tab', { name: 'Week' })).toHaveAttribute('aria-selected', 'true')
})

test('an employee sees only their own hours; a supervisor also their people\'s week', async ({ page }) => {
  await signIn(page, people.employee, undefined, '/reports')
  await expect(page.getByRole('tab')).toHaveText(['My hours'])
  await expect(page.getByText('Your hours by project and week.').first()).toBeVisible()

  await page.context().clearCookies()
  await signIn(page, people.supervisor, undefined, '/reports')
  await expect(page.getByRole('tab')).toHaveText(['Week', 'My hours'])
  await expect(page.getByRole('columnheader', { name: /^Person · week \d+$/ })).toBeVisible()
})
