import { readFileSync } from 'node:fs'
import path from 'node:path'
import { expect, type Page } from '@playwright/test'

/**
 * People of the scenario software-house (Bogus with a fixed seed, src/Punchcard.Api/Seed/Scenarios), one per kind of
 * menu. Their password is Seed__ScenarioPassword of docker-compose.yml, read from there so it is written in one place.
 */
export const people = {
  owner: 'arkadiusz.palka',
  manager: 'natanael.zukowska',
  supervisor: 'wawrzyniec.kaczmarski', // an employee with people of their own, no other role
  employee: 'elzbieta.maslowska', // nobody reports to them
  temporary: 'teodora.biernat', // the owner gives them a temporary password in a test (the stack starts clean)
  returned: 'jakubina.zdunek', // last month returned by the supervisor, with a comment (the scenario's dates follow today)
}

const compose = readFileSync(path.resolve(import.meta.dirname, '../../docker-compose.yml'), 'utf8')
export const password = process.env.E2E_PASSWORD ?? /Seed__ScenarioPassword:\s*"([^"]+)"/.exec(compose)?.[1] ?? ''

/** Every section in the menu, by its label. */
export const menu = ['Today', 'My week', 'My months', 'Approvals', 'Projects', 'Reports', 'People and accounts', 'Audit']

export async function signIn(page: Page, username: string, pass = password, at = '/') {
  await page.goto(at)
  await page.getByLabel('Username').fill(username)
  await page.getByLabel('Password', { exact: true }).fill(pass)
  await page.getByRole('button', { name: 'Sign in' }).click()
}

/** The labels of the sidebar links. */
export async function menuOf(page: Page) {
  const nav = page.locator('[data-sidebar="menu-button"]')
  await expect(nav.first()).toBeVisible()
  return (await nav.allInnerTexts()).map((t) => t.trim())
}

export const shot = (page: Page, name: string) =>
  page.screenshot({ path: path.resolve(import.meta.dirname, `../../docs/screens/${name}.png`), animations: 'disabled' })

/** The counter next to a section of the menu (nothing when zero). */
export const counterOf = (page: Page, label: string) =>
  page.locator('[data-sidebar="menu-item"]', { has: page.getByRole('link', { name: label, exact: true }) }).locator('[data-sidebar="menu-badge"]')

/** On People: searches the username (the API answers after a moment) and opens the one row found. */
export async function openPerson(page: Page, username: string) {
  await page.getByLabel('Search people').fill(username)
  const rows = page.getByRole('row', { name: /: open$/ })
  await expect(rows).toHaveCount(1)
  await rows.click()
}
