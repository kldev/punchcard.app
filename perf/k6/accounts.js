// Load test of the signed-in API, two scenarios at once:
// - readers: up to 100 virtual users, each signs in once as its own test user (user00001..user00100, from the seed)
//   and reads its account and slices of the account list;
// - admins: a few virtual users sign in as the administrator (owner) and create new accounts (perf-<run>-<vu>-<n>).
//   The created accounts stay in the database (not a production project); the next run uses a new run id.
//
// Run through perf/run.sh (starts the API with dotnet run and stops it after), or on its own against a running API:
//   ADMIN_PASSWORD=... k6 run -e BASE_URL=https://localhost:7219 perf/k6/accounts.js
// Environment: BASE_URL, VUS (readers, default 100), ADMIN_VUS (default 5), HOLD (time at full load, default 1m),
// SCENARIO_PASSWORD (default demo512!, Seed__ScenarioPassword), ADMIN_PASSWORD (required: the seed's administrator password, in sql.env).
import http from 'k6/http';
import { check, fail, sleep } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'https://localhost:7219';
const VUS = Number(__ENV.VUS || 100);
const ADMIN_VUS = Number(__ENV.ADMIN_VUS || 5);
const HOLD = __ENV.HOLD || '1m';
const PASSWORD = __ENV.SCENARIO_PASSWORD || 'demo512!';
const ADMIN_PASSWORD = __ENV.ADMIN_PASSWORD;
const JSON_HEADERS = { headers: { 'Content-Type': 'application/json' } };

// The same ramp for both scenarios: a quarter, then full load, hold, down.
const ramp = (target) => [
  { duration: '30s', target: Math.ceil(target / 4) },
  { duration: '30s', target },
  { duration: HOLD, target },
  { duration: '20s', target: 0 },
];

export const options = {
  // dotnet run serves the ASP.NET Core development certificate.
  insecureSkipTLSVerify: true,
  // k6 clears cookies after every iteration by default: keep the session cookie, a user signs in once.
  noCookiesReset: true,
  scenarios: {
    readers: {
      executor: 'ramping-vus',
      exec: 'reader',
      startVUs: 0,
      stages: ramp(VUS),
      gracefulRampDown: '10s',
    },
    admins: {
      executor: 'ramping-vus',
      exec: 'admin',
      startVUs: 0,
      stages: ramp(ADMIN_VUS),
      gracefulRampDown: '10s',
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    checks: ['rate>0.99'],
    // bcrypt is slow on purpose: signing in and creating an account (hashes the password) get more time than reading.
    'http_req_duration{name:sign-in}': ['p(95)<1500'],
    'http_req_duration{name:create-account}': ['p(95)<1500'],
    'http_req_duration{name:me}': ['p(95)<300'],
    'http_req_duration{name:accounts}': ['p(95)<500'],
    'http_req_duration{name:week}': ['p(95)<500'],
    'http_req_duration{name:my-hours}': ['p(95)<500'],
  },
};

function signIn(username, password) {
  const res = http.post(`${BASE_URL}/api/auth/sign-in`, JSON.stringify({ username, password }), {
    ...JSON_HEADERS,
    tags: { name: 'sign-in' },
  });
  check(res, { 'signed in': (r) => r.status === 200 });
  return res;
}

// The people of the seed scenario: the active accounts without a temporary password, but the administrator and the
// accounts of earlier runs (perf-...), which have passwords of their own.
function scenarioPeople() {
  const people = [];
  for (let page = 1; page <= 50; page++) {
    const res = http.get(`${BASE_URL}/api/accounts?status=active&sort=username&page=${page}&pageSize=100`);
    if (res.status !== 200) fail(`GET /api/accounts as the administrator: ${res.status}`);
    for (const a of res.json('content')) {
      if (!a.mustChangePassword && a.username !== 'administrator' && !a.username.startsWith('perf-')) {
        people.push(a.username);
      }
    }
    if (!res.json('hasMore')) break;
  }
  return people;
}

export function setup() {
  if (!ADMIN_PASSWORD) fail('ADMIN_PASSWORD is not set: the administrator password from sql.env.');
  if (signIn('administrator', ADMIN_PASSWORD).status !== 200) fail('The administrator does not sign in.');
  const people = scenarioPeople();
  if (people.length === 0) fail('No people to sign in as: run the seed with a scenario (Seed__Scenario).');
  // One id per run, so the accounts created by this run do not collide with the last one.
  return { run: Date.now().toString(36), people };
}

// Today in the API's calendar is close enough to the machine's date for a load test.
function today() {
  return new Date().toISOString().slice(0, 10);
}

export function reader(data) {
  if (__ITER === 0) signIn(data.people[(__VU - 1) % data.people.length], PASSWORD);

  const me = http.get(`${BASE_URL}/api/auth/me`, { tags: { name: 'me' } });
  check(me, { 'me is 200': (r) => r.status === 200 });

  const week = http.get(`${BASE_URL}/api/my/weeks/${today()}`, { tags: { name: 'week' } });
  check(week, { 'week is 200': (r) => r.status === 200 });

  const day = today();
  const report = http.get(`${BASE_URL}/api/reports/my-hours?from=${day.slice(0, 8)}01&to=${day}`, {
    tags: { name: 'my-hours' },
  });
  check(report, { 'my hours is 200': (r) => r.status === 200 });

  sleep(1);
}

export function admin(data) {
  // Every admin virtual user has its own session of the administrator account.
  if (__ITER === 0) signIn('administrator', ADMIN_PASSWORD);

  const page = 1 + Math.floor(Math.random() * 3);
  const list = http.get(`${BASE_URL}/api/accounts?sort=username&page=${page}&pageSize=25`, {
    tags: { name: 'accounts' },
  });
  check(list, { 'accounts is 200': (r) => r.status === 200 });

  const username = `perf-${data.run}-${__VU}-${__ITER}`;
  const res = http.post(
    `${BASE_URL}/api/accounts`,
    JSON.stringify({ username, password: `Perf-password-${data.run}` }),
    { ...JSON_HEADERS, tags: { name: 'create-account' } },
  );
  check(res, {
    'account created': (r) => r.status === 201,
    'the created username': (r) => r.status === 201 && r.json('username') === username,
  });

  sleep(1);
}
