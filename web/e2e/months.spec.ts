import { expect, test } from '@playwright/test'
import { counterOf, people, shot, signIn } from './people'

test('my months: the list newest first, a month with its hours and conversation', async ({ page }) => {
  await signIn(page, people.employee, undefined, '/months')
  await expect(page.getByRole('heading', { name: 'My months' })).toBeVisible()

  const rows = page.locator('tbody tr[aria-selected]')
  await expect(rows.first()).toBeVisible()
  expect(await rows.count()).toBeGreaterThan(1)
  // the newest month is chosen and is the current one, still open
  await expect(rows.first()).toHaveAttribute('aria-selected', 'true')
  await expect(rows.first()).toContainText('Draft')
  await expect(page.getByRole('button', { name: /^Send / })).toBeDisabled()
  await expect(page.getByText('A month is sent on its last day or later.')).toBeVisible()

  // an approved month: its hours by project and week, the address keeps it
  await page.locator('tbody tr', { hasText: 'Approved' }).first().click()
  await expect(page).toHaveURL(/\/months\?month=\d{4}-\d{2}$/)
  await expect(page.getByText(/^Approved/).first()).toBeVisible()
  await expect(page.getByRole('cell', { name: 'Together' })).toBeVisible()
  await page.reload()
  await expect(page.locator('tbody tr[aria-selected="true"]')).toContainText('Approved')
  await shot(page, '09-my-months')
})

test('a returned month is sent again with a comment and taken back', async ({ page }) => {
  await signIn(page, people.returned, undefined, '/months')
  const month = page.locator('tbody tr[aria-selected]').nth(1) // last month: past its last day
  await month.click()
  const card = page.locator('[data-slot="card"]').last()
  const counter = counterOf(page, 'My months')
  // the scenario leaves it returned: the menu counts it (an earlier run may have taken it back to a draft)
  if ((await month.textContent())?.includes('Returned')) await expect(counter).toHaveText('1')

  // a run that stopped half way left it sent: take it back first
  if (await card.getByRole('button', { name: 'Take back' }).isVisible()) {
    await card.getByRole('button', { name: 'Take back' }).click()
    await expect(card.getByRole('button', { name: /^Send / })).toBeEnabled()
  }

  const note = `All fixed, ${Date.now()}`
  await card.getByRole('button', { name: /^Send / }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog.getByText('Together')).toBeVisible()
  await dialog.getByLabel('Comment for your supervisor').fill(note)
  await shot(page, '07-send-month')
  await dialog.getByRole('button', { name: 'Send month' }).click()

  await expect(month).toContainText('Sent')
  await expect(counter).toHaveCount(0)
  await expect(card.getByText(note)).toBeVisible()
  await expect(card.getByText('sent', { exact: true }).last()).toBeVisible()

  await card.getByRole('button', { name: 'Take back' }).click()
  await expect(month).toContainText('Draft')
})

test('a comment without an action joins the conversation', async ({ page }) => {
  await signIn(page, people.returned, undefined, '/months')
  const card = page.locator('[data-slot="card"]').last()
  const text = `A question, ${Date.now()}`
  await card.getByLabel('Comment').fill(text)
  await card.getByRole('button', { name: 'Add' }).click()
  await expect(card.getByText(text)).toBeVisible()
  await expect(card.getByLabel('Comment')).toHaveValue('')
})
