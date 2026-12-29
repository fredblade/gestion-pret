// Drives the French UI in a headless browser through one complete file, and saves the screenshots
// used by the README. Needs a running stack: npm run walkthrough (BASE_URL, OUT_DIR optional).
import { chromium } from 'playwright';

const base = process.env.BASE_URL ?? 'http://localhost:4300';
const out = process.env.OUT_DIR ?? '../docs/images';
const password = process.env.DEMO_PASSWORD ?? 'Demo-Pret-2026!';
const problems = [];

const browser = await chromium.launch();

async function open(name) {
  const context = await browser.newContext({ viewport: { width: 1280, height: 860 }, locale: 'fr-CA' });
  const page = await context.newPage();
  page.setDefaultTimeout(15_000);
  page.on('pageerror', (error) => problems.push(`${name}: ${error.message}`));
  page.on('console', (message) => message.type() === 'error' && problems.push(`${name}: ${message.text()}`));
  await page.goto(`${base}/connexion`);
  await page.getByLabel('Courriel').fill(`${name}@demo.test`);
  await page.getByLabel('Mot de passe').fill(password);
  await page.getByRole('button', { name: 'Se connecter' }).click();
  await page.locator('.topbar').waitFor();
  return page;
}

const shot = (page, file, fullPage = false) => page.screenshot({ path: `${out}/${file}.png`, fullPage });
const step = (text) => console.log(`OK  ${text}`);

// Applicant: fills the form and submits.
const applicant = await open('demandeur');
await applicant.getByRole('link', { name: 'Nouvelle demande' }).click();
await applicant.getByLabel('Montant ($)').fill('24000');
await applicant.getByLabel('But du prêt').fill("Achat d'un véhicule d'occasion");
await applicant.getByLabel('Revenu annuel brut').fill('78000');
await applicant.getByLabel('Coût mensuel du logement').fill('1450');
await applicant.getByLabel('Autres paiements de dettes').fill('420');
await shot(applicant, 'formulaire', true);
await applicant.getByRole('button', { name: 'Enregistrer le brouillon' }).click();
await applicant.getByRole('button', { name: 'Soumettre la demande' }).click();
await applicant.getByRole('button', { name: 'Retirer la demande' }).waitFor();
const url = applicant.url();
const number = (await applicant.locator('h1').innerText()).split(' ')[0];
if (await applicant.getByText('Explication du score').count()) problems.push('The applicant can see the score');
step(`applicant submitted ${number} and sees no score`);

// Analyst: finds it in the queue, takes it, recommends.
const analyst = await open('analyste');
await analyst.getByLabel('Recherche').fill('');
await analyst.locator('tbody tr').first().waitFor();
await shot(analyst, 'file-de-travail');
await analyst.goto(url);
await analyst.getByRole('button', { name: 'Prendre en charge' }).click();
await analyst.getByRole('button', { name: 'Recommander le refus' }).waitFor();
await analyst.getByLabel('Justification').fill("Revenu et dettes vérifiés à partir des pièces fournies.");
const refusedByScore = await analyst.locator('.score-head').getByText('Refuser', { exact: true }).count();
await analyst
  .getByRole('button', { name: refusedByScore ? 'Recommander le refus' : "Recommander l'approbation" })
  .click();
await analyst.getByText('En approbation').first().waitFor();
if (await analyst.getByRole('button', { name: 'Approuver' }).count()) problems.push('The analyst can approve');
step('analyst reviewed and recommended, with no approval button');

// Manager: reads the explanation and decides.
const manager = await open('gestionnaire');
await manager.locator('.tiles').waitFor();
await shot(manager, 'tableau-de-bord', true);
const download = manager.waitForEvent('download');
await manager.getByRole('button', { name: 'Exporter vers Excel' }).click();
step(`manager downloaded ${(await download).suggestedFilename()}`);
// Signing in again is not needed: the session lives in the tab.
await manager.goto(url);
await manager.getByRole('heading', { name: 'Explication du score' }).waitFor();
await shot(manager, 'decision', true);
await manager.getByLabel('Justification').fill('Décision conforme à la recommandation et à la politique.');
await manager.getByRole('button', { name: refusedByScore ? 'Refuser' : 'Approuver', exact: true }).click();
await manager.getByRole('heading', { name: 'Actions' }).waitFor({ state: 'detached' });
await manager.getByText('Intégrité vérifiée').waitFor();
step('manager decided; audit chain verified on screen');

// Administrator: simulates a stricter policy.
const admin = await open('admin');
await admin.getByLabel('Approbation à partir de').fill('85');
await admin.getByLabel('Examen manuel à partir de').fill('60');
await admin.getByRole('button', { name: "Simuler l'impact" }).click();
const impact = admin.getByRole('heading', { name: /Impact sur/ });
await impact.waitFor();
step(await impact.innerText());
await impact.scrollIntoViewIfNeeded();
await shot(admin, 'simulation-politique');

await browser.close();
if (problems.length) {
  console.error(problems.join('\n'));
  process.exit(1);
}
console.log('Walkthrough passed with no browser console errors');
