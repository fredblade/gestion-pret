// End-to-end smoke check through the web proxy of a running stack: node e2e/smoke.mjs [url]
// Walks the main flow with every role, including what each one must not be able to do.
const base = process.argv[2] ?? process.env.BASE_URL ?? 'http://localhost:4300';
const password = process.env.DEMO_PASSWORD ?? 'Demo-Pret-2026!';
let failures = 0;

async function call(token, method, path, body) {
  const response = await fetch(base + path, {
    method,
    headers: {
      ...(token && { Authorization: `Bearer ${token}` }),
      ...(body && { 'Content-Type': 'application/json' }),
    },
    body: body && JSON.stringify(body),
  });
  const type = response.headers.get('content-type') ?? '';
  const data = type.includes('json') ? await response.json() : await response.text();
  return { status: response.status, data };
}

function check(label, actual, expected) {
  const ok = actual === expected;
  if (!ok) failures++;
  console.log(`${ok ? 'PASS' : 'FAIL'}  ${label}: ${actual}${ok ? '' : ` (expected ${expected})`}`);
}

async function signIn(name) {
  const { status, data } = await call(null, 'POST', '/api/auth/login', { email: `${name}@demo.test`, password });
  if (status !== 200) throw new Error(`Sign-in failed for ${name}: ${status}`);
  return data.token;
}

const page = await fetch(base);
check('the web application is served', page.status, 200);
check('a content security policy is set', Boolean(page.headers.get('content-security-policy')), true);
check('anonymous access is refused', (await call(null, 'GET', '/api/applications')).status, 401);

const [applicant, analyst, manager, admin] = await Promise.all(
  ['demandeur', 'analyste', 'gestionnaire', 'admin'].map(signIn),
);

const details = {
  product: 'Auto', amount: 22000, termMonths: 60, purpose: "Achat d'un véhicule d'occasion",
  annualGrossIncome: 88000, monthlyHousingCost: 1350, monthlyDebtPayments: 180,
  employmentStatus: 'Permanent', employmentMonths: 40,
};

console.log('\nApplicant');
let { status, data: file } = await call(applicant, 'POST', '/api/applications', details);
check('creates a draft', file.status, 'Draft');
check('is refused an amount under the product minimum',
  (await call(applicant, 'POST', '/api/applications', { ...details, amount: 2000 })).status, 422);
check('gets field errors for invalid input', (await call(applicant, 'POST', '/api/applications', {})).status, 400);
({ data: file } = await call(applicant, 'POST', `/api/applications/${file.id}/submit`, { version: file.version }));
check('submits it', file.status, 'Submitted');
check('does not receive the internal assessment', file.assessment, null);
check('cannot take it in review',
  (await call(applicant, 'POST', `/api/applications/${file.id}/start-review`, { version: file.version })).status, 403);
check('cannot read the dashboard', (await call(applicant, 'GET', '/api/reporting/dashboard')).status, 403);

console.log('\nAnalyst');
({ data: file } = await call(analyst, 'POST', `/api/applications/${file.id}/start-review`, { version: file.version }));
check('takes the file', file.status, 'UnderReview');
const { evaluation } = file.assessment;
console.log(`      score ${evaluation.score}/100, ${evaluation.recommendation}, ${evaluation.rules.length} rules explained`);
const approve = evaluation.recommendation !== 'Refuse';
const comment = 'Pièces vérifiées : revenu et dettes conformes à la déclaration.';
({ data: file } = await call(analyst, 'POST', `/api/applications/${file.id}/recommendation`,
  { version: file.version, approve, comment }));
check('sends a recommendation', file.status, 'PendingApproval');
check('cannot approve it (separation of duties)',
  (await call(analyst, 'POST', `/api/applications/${file.id}/decision`, { version: file.version, approve, comment })).status, 403);

console.log('\nManager');
check('is refused a decision made on a stale version',
  (await call(manager, 'POST', `/api/applications/${file.id}/decision`, { version: file.version - 1, approve, comment })).status, 409);
({ data: file } = await call(manager, 'POST', `/api/applications/${file.id}/decision`,
  { version: file.version, approve, comment }));
check('decides', file.status, approve ? 'Approved' : 'Refused');
check('cannot decide twice',
  (await call(manager, 'POST', `/api/applications/${file.id}/decision`, { version: file.version, approve, comment })).status, 409);
const audit = (await call(manager, 'GET', `/api/applications/${file.id}/audit`)).data;
check('finds an intact audit chain', audit.chainValid, true);
check('with one line per step', audit.entries.length, 5);
const dashboard = await call(manager, 'GET', '/api/reporting/dashboard');
check('reads the dashboard', dashboard.status, 200);
console.log(`      ${dashboard.data.submitted} submitted, approval rate ${dashboard.data.approvalRate}, median ${dashboard.data.medianDaysToDecision} days`);
const csv = await call(manager, 'GET', '/api/reporting/applications.csv');
check('exports CSV containing the file', csv.data.includes(file.number), true);
check('exports Excel', (await call(manager, 'GET', '/api/reporting/applications.xlsx')).status, 200);
check('cannot manage users', (await call(manager, 'GET', '/api/users')).status, 403);

console.log('\nAdministrator');
check('lists users', (await call(admin, 'GET', '/api/users')).status, 200);
check('cannot read loan files', (await call(admin, 'GET', '/api/applications')).status, 403);
const [policy] = (await call(admin, 'GET', '/api/scoring-policies')).data;
const stricter = { ...policy.definition, approveAt: 85, reviewAt: 60 };
const impact = (await call(admin, 'POST', '/api/scoring-policies/impact', { definition: stricter })).data;
check('simulates a stricter policy without publishing it', impact.changed > 0, true);
console.log(`      ${impact.changed} of ${impact.applications} files would get another recommendation; approve ${impact.current.approve} -> ${impact.proposed.approve}`);
check('is refused an inconsistent policy',
  (await call(admin, 'POST', '/api/scoring-policies/impact', { definition: { ...stricter, reviewAt: 90 } })).status, 400);

console.log(failures ? `\n${failures} check(s) failed` : '\nAll checks passed');
process.exit(failures ? 1 : 0);
