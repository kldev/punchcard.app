import { readFileSync } from 'node:fs'
import { expect, test } from '@playwright/test'
import { people, shot, signIn } from './people'

test('a manager reads all projects, one project by person and week, a CSV file, projects without people and the people by day', async ({ page }) => {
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

  await page.getByRole('tab', { name: 'People', exact: true }).click()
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
  await expect(page.getByRole('tab', { name: 'People', exact: true })).toHaveAttribute('aria-selected', 'true')
})

test('every report but My hours reads a whole month: people by week, all projects in the month', async ({ page }) => {
  await signIn(page, people.manager, undefined, '/reports?tab=week')
  const week = await page.getByRole('columnheader', { name: /^Person · week \d+$/ }).innerText()
  expect(week).toBeTruthy()

  // the month of the week's Sunday, a column per week (Monday to Sunday, cut to the month)
  await page.getByRole('group', { name: 'Period' }).getByRole('button', { name: 'month' }).click()
  await expect(page).toHaveURL(/tab=week&period=month&month=\d{4}-\d{2}$/)
  const month = page.getByRole('columnheader', { name: /^Person · [A-Z][a-z]+ \d{4}$/ })
  await expect(month).toBeVisible()
  const weeks = page.getByRole('columnheader', { name: /^\d{1,2}–\d{1,2} [A-Z][a-z]{2}$/ })
  expect(await weeks.count()).toBeGreaterThanOrEqual(4)
  await expect(page.getByRole('columnheader', { name: 'Month', exact: true })).toBeVisible()
  await expect(page.getByRole('row').nth(1)).toContainText(/(Draft|Sent|Approved|Returned)$/)
  await shot(page, '17-report-month')

  const name = await month.innerText()
  await page.getByRole('button', { name: 'Previous month' }).click()
  await expect(month).not.toHaveText(name)

  // the other tabs keep the month; a reload too
  await page.getByRole('tab', { name: 'All projects' }).click()
  await expect(page).toHaveURL(/tab=all&period=month&month=/)
  await expect(page.getByText('Hours in period')).toBeVisible()
  await page.reload()
  await expect(page.getByRole('group', { name: 'Period' }).getByRole('button', { name: 'month' })).toHaveAttribute('aria-pressed', 'true')

  // back to a week: the first week of the month
  await page.getByRole('group', { name: 'Period' }).getByRole('button', { name: 'week' }).click()
  await expect(page).toHaveURL(/tab=all&week=\d{4}-\d{2}-\d{2}$/)
  await expect(page.getByRole('button', { name: 'Previous week' })).toBeVisible()
})

test('an employee sees only their own hours; a supervisor also their people\'s week', async ({ page }) => {
  await signIn(page, people.employee, undefined, '/reports')
  await expect(page.getByRole('tab')).toHaveText(['My hours'])
  await expect(page.getByText('Your hours by project and week.').first()).toBeVisible()

  await page.context().clearCookies()
  await signIn(page, people.supervisor, undefined, '/reports')
  await expect(page.getByRole('tab')).toHaveText(['People', 'My hours'])
  await expect(page.getByRole('columnheader', { name: /^Person · week \d+$/ })).toBeVisible()
})
