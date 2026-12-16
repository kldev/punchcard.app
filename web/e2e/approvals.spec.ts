import { expect, request, test, type APIRequestContext } from '@playwright/test'
import { password, people, shot, signIn } from './people'

const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:8095'

/** An API client signed in as [username], for setting the state back after a test. */
async function as(username: string): Promise<APIRequestContext> {
  const api = await request.newContext({ baseURL })
  const res = await api.post('/api/auth/sign-in', { data: { username, password } })
  expect(res.ok()).toBeTruthy()
  return api
}

/** The person sends their month (again), with the version they read. */
async function send(username: string, month: string) {
  const api = await as(username)
  const mine = await (await api.get(`/api/my/months/${month}`)).json()
  expect((await api.post(`/api/my/months/${month}/send`, { data: { rowVersion: mine.rowVersion, comment: 'Sent again by the e2e test.' } })).ok()).toBeTruthy()
  await api.dispose()
}

/** The owner reopens an approved month and the person sends it again: the month waits as the scenario left it. */
async function sentAgain(employeeId: string, username: string, month: string) {
  const owner = await as(people.owner)
  const m = await (await owner.get(`/api/months/${employeeId}/${month}`)).json()
  expect((await owner.post(`/api/months/${employeeId}/${month}/reopen`, { data: { rowVersion: m.rowVersion, comment: 'Reopened by the e2e test.' } })).ok()).toBeTruthy()
  await owner.dispose()
  await send(username, month)
}

/** The waiting month of a person, from the supervisor's list. */
async function waiting(api: APIRequestContext, name: string) {
  const list = await (await api.get('/api/months')).json()
  return list.content.find((m: { employeeName: string }) => m.employeeName === name) as { employeeId: string; month: string }
}

test('a supervisor returns a month with a comment and approves it when it comes back', async ({ page }) => {
  const name = 'Roderyk Marczak'
  const supervisor = await as(people.supervisor)
  const { employeeId, month } = await waiting(supervisor, name)
  await supervisor.dispose()

  await signIn(page, people.supervisor, undefined, '/approvals')
  const row = page.getByRole('row', { name: new RegExp(`^${name} .*: open$`) })
  await expect(row).toBeVisible()
  await shot(page, '11-approvals')

  await row.click()
  const dialog = page.getByRole('dialog')
  await expect(dialog.getByRole('grid')).toBeVisible()
  await expect(dialog.getByText('Since your return')).toBeVisible()
  await expect(dialog.getByRole('button', { name: 'Return' })).toBeDisabled()
  await dialog.getByLabel('Your comment').fill('Please check the last week.')
  await shot(page, '12-approval-dialog')
  await dialog.getByRole('button', { name: 'Return' }).click()
  await expect(page.getByText(/: returned with your comment\.$/)).toBeVisible()
  await expect(row).toHaveCount(0)

  await send('roderyk.marczak', month)
  await page.reload()
  await row.click()
  await expect(dialog.getByText('Please check the last week.').last()).toBeVisible()
  await expect(dialog.getByText(/nothing was written since/)).toBeVisible()
  await dialog.getByRole('button', { name: 'Approve' }).click()
  await expect(page.getByText(/: approved\.$/)).toBeVisible()
  await expect(row).toHaveCount(0)

  await sentAgain(employeeId, 'roderyk.marczak', month)
})

test('an owner approves several picked months at once', async ({ page }) => {
  const name = 'Olga Kozioł'
  const owner = await as(people.owner)
  const { employeeId, month } = await waiting(owner, name)
  await owner.dispose()

  await signIn(page, people.owner, undefined, '/approvals')
  await page.getByRole('checkbox', { name: new RegExp(`^Pick ${name} `) }).click()
  await page.getByRole('button', { name: /Approve 1 picked/ }).click()
  await expect(page.getByText('1 month approved.')).toBeVisible()
  await expect(page.getByRole('row', { name: new RegExp(`^${name} .*: open$`) })).toHaveCount(0)

  await sentAgain(employeeId, 'olga.koziol', month)
})
