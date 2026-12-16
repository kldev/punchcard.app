import { expect, request, test } from '@playwright/test'
import { password, people, shot, signIn } from './people'

const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:8095'
const person = { username: 'roderyk.marczak', name: 'Roderyk Marczak' } // reports to people.supervisor, last month waits

async function as(username: string) {
  const api = await request.newContext({ baseURL })
  expect((await api.post('/api/auth/sign-in', { data: { username, password } })).ok()).toBeTruthy()
  return api
}

test('a returned month reaches the person in the bell: opened, read, deleted, cleared', async ({ page }) => {
  // the supervisor returns the waiting month with a comment
  const comment = `Check the last week, ${Date.now()}`
  const supervisor = await as(people.supervisor)
  const list = await (await supervisor.get('/api/months')).json()
  const { employeeId, month } = list.content.find((m: { employeeName: string }) => m.employeeName === person.name)
  const sent = await (await supervisor.get(`/api/months/${employeeId}/${month}`)).json()
  expect((await supervisor.post(`/api/months/${employeeId}/${month}/return`, { data: { rowVersion: sent.rowVersion, comment } })).ok()).toBeTruthy()
  await supervisor.dispose()

  await signIn(page, person.username)
  const bell = page.getByRole('button', { name: /^Notifications: \d+ new$/ })
  await expect(bell).toBeVisible()
  const before = Number(/(\d+) new/.exec((await bell.getAttribute('aria-label')) ?? '')?.[1])
  await bell.click()
  const drawer = page.getByRole('dialog', { name: 'Notifications' })
  const told = drawer.getByRole('listitem').filter({ hasText: comment })
  await expect(told).toContainText('Wawrzyniec Kaczmarski returned your')
  await shot(page, '22-notifications')

  // opening it reads it and goes to the month
  await told.getByRole('button', { name: /^Wawrzyniec Kaczmarski returned your/ }).click()
  await expect(page).toHaveURL(/\/months\?month=\d{4}-\d{2}$/)
  await expect(page.getByRole('button', { name: before > 1 ? `Notifications: ${before - 1} new` : 'Notifications' })).toBeVisible()

  // deleted, then everything cleared
  await page.getByRole('button', { name: /^Notifications/ }).click()
  await drawer.getByRole('button', { name: /^Delete: .*returned your/ }).first().click()
  await expect(drawer.getByRole('listitem').filter({ hasText: comment })).toHaveCount(0)
  await drawer.getByRole('button', { name: 'Clear all' }).click()
  await expect(drawer.getByText('Nothing new.')).toBeVisible()

  // the month waits again, as the scenario left it
  const api = await as(person.username)
  const mine = await (await api.get(`/api/my/months/${month}`)).json()
  expect((await api.post(`/api/my/months/${month}/send`, { data: { rowVersion: mine.rowVersion, comment: 'Sent again by the e2e test.' } })).ok()).toBeTruthy()
  await api.dispose()
})
