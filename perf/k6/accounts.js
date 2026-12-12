// Load test of the signed-in API: 100 virtual users ramp up, each signs in once as its own test user
// (user00001..user00100, from the seed) and then reads its account and slices of the account list.
//
// Run through perf/run.sh (starts the API with dotnet run and stops it after), or on its own against a running API:
//   k6 run -e BASE_URL=https://localhost:7219 perf/k6/accounts.js
// Environment: BASE_URL, VUS (default 100), HOLD (time at full load, default 1m), TEST_PASSWORD (default user512!).
import http from 'k6/http';
import { check, sleep } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'https://localhost:7219';
const VUS = Number(__ENV.VUS || 100);
const HOLD = __ENV.HOLD || '1m';
const PASSWORD = __ENV.TEST_PASSWORD || 'user512!';
const JSON_HEADERS = { headers: { 'Content-Type': 'application/json' } };

export const options = {
  // dotnet run serves the ASP.NET Core development certificate.
  insecureSkipTLSVerify: true,
  // k6 clears cookies after every iteration by default: keep the session cookie, a user signs in once.
  noCookiesReset: true,
  scenarios: {
    accounts: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '30s', target: Math.ceil(VUS / 4) },
        { duration: '30s', target: VUS },
        { duration: HOLD, target: VUS },
        { duration: '20s', target: 0 },
      ],
      gracefulRampDown: '10s',
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    checks: ['rate>0.99'],
    // bcrypt is slow on purpose: signing in is allowed more time than reading.
    'http_req_duration{name:sign-in}': ['p(95)<1500'],
    'http_req_duration{name:me}': ['p(95)<300'],
    'http_req_duration{name:accounts}': ['p(95)<500'],
  },
};

function signIn() {
  // Each virtual user is its own test user, so sessions do not share an account.
  const username = `user${String(__VU).padStart(5, '0')}`;
  const res = http.post(
    `${BASE_URL}/api/auth/sign-in`,
    JSON.stringify({ username, password: PASSWORD }),
    { ...JSON_HEADERS, tags: { name: 'sign-in' } },
  );
  check(res, { 'signed in': (r) => r.status === 200 });
}

export default function () {
  if (__ITER === 0) signIn();

  const me = http.get(`${BASE_URL}/api/auth/me`, { tags: { name: 'me' } });
  check(me, { 'me is 200': (r) => r.status === 200 });

  const page = 1 + Math.floor(Math.random() * 20);
  const list = http.get(`${BASE_URL}/api/accounts?search=user&sort=username&page=${page}&pageSize=25`, {
    tags: { name: 'accounts' },
  });
  check(list, {
    'accounts is 200': (r) => r.status === 200,
    'a full slice': (r) => r.status === 200 && r.json('content').length === 25,
  });

  sleep(1);
}
