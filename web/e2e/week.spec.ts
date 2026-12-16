import { expect, test, type Page } from '@playwright/test'
import { people, shot, signIn } from './people'

const who = people.supervisor // nobody else's tests type in this person's week

/** The first open cell of the sheet (the earliest assigned day of the week that is not in the future). */
const firstCell = (page: Page) => page.locator('input[data-cell]').first()

/** A value different from what the cell holds, so every run changes it. */
const other = (value: string) => (value === '1:00' ? '2:00' : '1:00')

test('typing, undo, a wrong value and a save that stays after a reload', async ({ page }) => {
  await signIn(page, who, undefined, '/week')
  await expect(page.getByRole('grid')).toBeVisible()
  const cell = firstCell(page)
  const before = await cell.inputValue()
  const next = other(before)

  await cell.fill('abc')
  await expect(page.getByRole('alert').filter({ hasText: 'Type hours like 8, 7:30 or 7,5.' })).toBeVisible()
  await cell.fill('7:10')
  await expect(page.getByRole('alert').filter({ hasText: 'steps of 15 minutes' })).toBeVisible()

  await cell.fill(next)
  await expect(page.getByText('1 change')).toBeVisible()
  await shot(page, '05-week-typing')
  await page.getByRole('button', { name: 'Undo' }).click()
  await page.getByRole('button', { name: 'Undo' }).click()
  await page.getByRole('button', { name: 'Undo' }).click()
  await expect(cell).toHaveValue(before)
  await expect(page.getByText('No changes')).toBeVisible()

  await cell.fill(next)
  await page.keyboard.press('Control+s')
  await expect(page.getByText('Saved 1 cell.')).toBeVisible()
  await expect(page.getByText('No changes')).toBeVisible()
  await page.reload()
  await expect(firstCell(page)).toHaveValue(next)
  await shot(page, '04-week')
})

test('a cell saved in another tab is not overwritten: the person picks', async ({ page, context }) => {
  await signIn(page, who, undefined, '/week')
  const mine = firstCell(page)
  const before = await mine.inputValue()

  // the same week in a second tab saves the cell first
  const tab = await context.newPage()
  await tab.goto('/week')
  await firstCell(tab).fill('3:00' === before ? '4:00' : '3:00')
  const theirs = await firstCell(tab).inputValue()
  await tab.getByRole('button', { name: 'Save' }).click()
  await expect(tab.getByText('Saved 1 cell.')).toBeVisible()
  await tab.close()

  await mine.fill('5:00')
  await page.getByRole('button', { name: 'Save' }).click()
  const conflict = page.getByRole('alert').filter({ hasText: 'was changed elsewhere' })
  await expect(conflict).toBeVisible()
  await shot(page, '06-week-conflict')
  await conflict.getByRole('button', { name: /Take saved/ }).click()
  await expect(mine).toHaveValue(theirs)
  await expect(page.getByText('No changes')).toBeVisible()
})

test('leaving a week with changes asks first; a week of an approved month is closed', async ({ page }) => {
  await signIn(page, who, undefined, '/week')
  await firstCell(page).fill(other(await firstCell(page).inputValue()))
  await page.getByRole('button', { name: 'Previous week' }).click()
  await expect(page.getByRole('heading', { name: 'Leave the week without saving?' })).toBeVisible()
  await page.getByRole('button', { name: 'Drop changes' }).click()
  await expect(page).toHaveURL(/\/week\?week=\d{4}-\d{2}-\d{2}$/)

  // six weeks back: a month the scenario approved
  for (let i = 0; i < 5; i++) await page.getByRole('button', { name: 'Previous week' }).click()
  await expect(page.getByText(/Approved/).first()).toBeVisible()
  await expect(page.getByRole('grid')).toBeVisible()
  await expect(page.locator('input[data-cell]')).toHaveCount(0)
})

test('a note of a cell: Shift+Enter, Undo, saved with the hours and kept after a reload', async ({ page }) => {
  await signIn(page, who, undefined, '/week')
  const cell = firstCell(page)
  await cell.fill(other(await cell.inputValue())) // hours in the cell: a cell without hours keeps no note
  const note = `Reviewed the release, ${Date.now()}`

  await cell.press('Shift+Enter')
  const popover = page.getByRole('dialog').filter({ hasText: 'Note' })
  const field = popover.getByLabel('Note')
  await expect(field).toHaveAttribute('maxlength', '500')
  await field.fill('x'.repeat(501))
  expect((await field.inputValue()).length).toBeLessThanOrEqual(500) // longer is refused (51003)
  await field.fill(note)
  await shot(page, '08-week-note')
  await popover.getByRole('button', { name: 'Done' }).click()
  await expect(cell).toBeFocused() // the focus is back in the cell
  await expect(cell.locator('xpath=..')).toHaveAttribute('title', note)

  // Undo takes the note back first, like a typed number
  await page.getByRole('button', { name: 'Undo' }).click()
  await expect(cell.locator('xpath=..')).not.toHaveAttribute('title', note)
  await cell.press('Shift+Enter')
  await field.fill(note)
  await popover.getByRole('button', { name: 'Done' }).click()

  await page.keyboard.press('Control+s')
  await expect(page.getByText(/^Saved 1 cell\.$/)).toBeVisible()
  await page.reload()
  await expect(firstCell(page).locator('xpath=..')).toHaveAttribute('title', note)

  // the note taken away again: the cell as other tests expect it
  await firstCell(page).press('Shift+Enter')
  await field.fill('')
  await popover.getByRole('button', { name: 'Done' }).click()
  await page.keyboard.press('Control+s')
  await expect(page.getByText(/^Saved 1 cell\.$/)).toBeVisible()
})
