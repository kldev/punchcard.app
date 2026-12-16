import { expect, request, test, type APIRequestContext } from '@playwright/test'
import { counterOf, password, people, shot, signIn } from './people'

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
  const before = (await (await supervisor.get('/api/months')).json()).content.length as number
  await supervisor.dispose()

  await signIn(page, people.supervisor, undefined, '/approvals')
  const row = page.getByRole('row', { name: new RegExp(`^${name} .*: open$`) })
  await expect(row).toBeVisible()
  const counter = counterOf(page, 'Approvals')
  await expect(counter).toHaveText(String(before))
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
  // the counter follows the decision
  if (before > 1) await expect(counter).toHaveText(String(before - 1))
  else await expect(counter).toHaveCount(0)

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

test('an owner reopens an approved month from Decided; its supervisor reads it there without Reopen', async ({ page }) => {
  const name = 'Luiza Kruszewski' // supervised by people.supervisor, last month approved by them; no other test uses her
  const username = 'luiza.kruszewski'
  const today = new Date()
  const last = new Date(Date.UTC(today.getFullYear(), today.getMonth() - 1, 1))
  const month = last.toISOString().slice(0, 10)
  const label = last.toLocaleString('en-GB', { month: 'long', year: 'numeric', timeZone: 'UTC' })
  const row = page.getByRole('row', { name: `${name} ${label}: open` })

  await signIn(page, people.owner, undefined, '/approvals?tab=decided')
  await page.getByLabel('Month').click()
  await page.getByRole('option', { name: label }).click()
  await expect(row).toBeVisible()
  await shot(page, '11-approvals-decided')

  await row.click()
  const dialog = page.getByRole('dialog')
  await expect(dialog.getByRole('grid')).toBeVisible()
  await expect(dialog.getByRole('button', { name: 'Approve' })).toHaveCount(0)
  await expect(dialog.getByRole('button', { name: 'Reopen' })).toBeDisabled()
  await dialog.getByLabel('Your comment').fill('The 3rd belongs to another project, please fix it.')
  await dialog.getByRole('button', { name: 'Reopen' }).click()
  await expect(page.getByText(/: reopened with your comment\.$/)).toBeVisible()
  // now returned, and her supervisor decides about it again: gone from the owner's list (approved months only of others)
  await expect(row).toHaveCount(0)

  // the person sees the month returned, with the comment
  const person = await as(username)
  const mine = await (await person.get(`/api/my/months/${month}`)).json()
  expect(mine.status).toBe('returned')
  expect(JSON.stringify(mine.comments)).toContain('The 3rd belongs to another project')
  await person.dispose()

  // set back: sent again, approved by the supervisor, as the scenario left it
  await send(username, month)
  const supervisor = await as(people.supervisor)
  const { employeeId } = await waiting(supervisor, name)
  const m = await (await supervisor.get(`/api/months/${employeeId}/${month}`)).json()
  expect((await supervisor.post(`/api/months/${employeeId}/${month}/approve`, { data: { rowVersion: m.rowVersion } })).ok()).toBeTruthy()
  await supervisor.dispose()

  await page.context().clearCookies()
  await signIn(page, people.supervisor, undefined, '/approvals?tab=decided')
  await row.click()
  await expect(dialog.getByRole('grid')).toBeVisible()
  await expect(dialog.getByRole('button', { name: 'Reopen' })).toHaveCount(0)
})
