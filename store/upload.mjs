#!/usr/bin/env node
// Takes the texts and pictures of store/ to App Store Connect: for iPhone and iPad, or with --mac for the Mac.
// Declarations (age rating, content rights) are in store/declarations.json, which exists only once Tero has approved its answers.
// App Privacy is answered on the web.
//   set -a; . ~/code/appstoreconnect.env; set +a
//   node store/upload.mjs                              shows the state and what is missing
//   node store/upload.mjs --live [texts] [pictures] [record] [tips] [build=9] [declare]
//   node store/upload.mjs --mac …                      the same for the Mac version (the price, the tips and the age rating are shared)
//   node store/upload.mjs --submit                     sends the version and the tips to review: only with Tero's leave
import fs from 'node:fs'; import path from 'node:path'; import crypto from 'node:crypto';
const HERE = import.meta.dirname, APP = '6852210959', VERSION = '1.0.4', SITE = 'https://inetor.fi/nomansforest/';
const LOCALES = ['en-US', 'fi'], NOT_IN = ['CHN']; // China asks for a licence for games
const MAC = process.argv.includes('--mac'), PLATFORM = MAC ? 'MAC_OS' : 'IOS';
const DEVICES = MAC ? { mac: 'APP_DESKTOP' } : { iphone: 'APP_IPHONE_67', ipad: 'APP_IPAD_PRO_3GEN_129' };
const TIPS = [
  ['small', '1.99', { 'en-US': 'Small tip', fi: 'Pieni tippi' }], ['medium', '4.99', { 'en-US': 'Good tip', fi: 'Reilu tippi' }],
  ['large', '9.99', { 'en-US': 'Big tip', fi: 'Suuri tippi' }]];
const THANKS = { 'en-US': 'Outfits, names and faces for your men', fi: 'Asut, nimet ja kasvot omille miehille' };
const has = w => process.argv.includes(w), value = n => process.argv.find(a => a.startsWith(n + '='))?.split('=')[1];
const text = (...p) => fs.readFileSync(path.join(HERE, ...p), 'utf8').trim();
/** The Mac is played with the mouse: its own paragraph in place of the one about tapping. */
const description = l => {
  const parts = text(l, 'description.txt').split('\n\n'), at = parts.findIndex(p => /^(TAP|NAPAUTA)/.test(p));
  if (at < 0) throw new Error(`${l}: no paragraph about tapping`);
  if (MAC) parts[at] = text(l, 'mac-controls.txt');
  return parts.join('\n\n');
};
const reviewNotes = () => text(MAC ? 'review-notes-mac.txt' : 'review-notes.txt');

const e = process.env, b64 = o => Buffer.from(JSON.stringify(o)).toString('base64url');
function token() {
  const now = Math.floor(Date.now() / 1000), head = b64({ alg: 'ES256', kid: e.ASC_KEY_ID, typ: 'JWT' }) + '.' + b64({ iss: e.ASC_ISSUER_ID, iat: now, exp: now + 900, aud: 'appstoreconnect-v1' });
  return head + '.' + crypto.sign('sha256', Buffer.from(head), { key: fs.readFileSync(e.ASC_KEY_PATH.replace(/^~/, e.HOME)), dsaEncoding: 'ieee-p1363' }).toString('base64url');
}
async function call(method, url, body) {
  for (let turn = 0; ; turn++) {
    let r;
    try { r = await fetch('https://api.appstoreconnect.apple.com/' + (/^v\d\//.test(url) ? url : 'v1/' + url), { method, headers: { Authorization: 'Bearer ' + token(), 'Content-Type': 'application/json' }, body: body && JSON.stringify(body) }); }
    catch (x) { if (turn < 3) continue; throw x; }
    const raw = await r.text(), json = raw ? JSON.parse(raw) : {};
    if (r.ok) return json;
    throw Object.assign(new Error(`${method} ${url}: ${r.status} ${JSON.stringify(json.errors?.map(x => [x.code, x.detail, x.meta?.associatedErrors]))}`), { status: r.status });
  }
}
const get = async u => (await call('GET', u)).data, maybe = async u => { try { return await get(u); } catch (x) { if (x.status === 404) return null; throw x; } };
async function all(u) { const out = []; while (u) { const page = await call('GET', u); out.push(...page.data); u = page.links?.next?.replace('https://api.appstoreconnect.apple.com/', ''); } return out; }
const ref = (type, id) => ({ data: { type, id } });
const change = (type, id, attributes, relationships) => call('PATCH', `${type}/${id}`, { data: { type, id, attributes, relationships } });
const make = async (type, attributes, relationships, v = 'v1') => (await call('POST', `${v}/${type}`, { data: { type, attributes, relationships } })).data;

async function picture(type, owner, file) {
  const bytes = fs.readFileSync(file), made = await make(type, { fileName: path.basename(file), fileSize: bytes.length }, owner);
  for (const o of made.attributes.uploadOperations) {
    const r = await fetch(o.url, { method: o.method, headers: Object.fromEntries(o.requestHeaders.map(h => [h.name, h.value])), body: bytes.subarray(o.offset, o.offset + o.length) });
    if (!r.ok) throw new Error(`${file}: ${r.status}`);
  }
  await change(type, made.id, { uploaded: true, sourceFileChecksum: crypto.createHash('md5').update(bytes).digest('hex') });
  return made.id;
}

const version = (await get(`apps/${APP}/appStoreVersions?filter[platform]=${PLATFORM}&limit=1`))[0], info = (await get(`apps/${APP}/appInfos`))[0];
const localizations = () => get(`appStoreVersions/${version.id}/appStoreVersionLocalizations`);
const files = (l, d) => { const dir = path.join(HERE, l, d); return fs.existsSync(dir) ? fs.readdirSync(dir).filter(f => f.endsWith('.jpg')).sort().map(f => path.join(dir, f)) : []; };
const tipId = t => `fi.inetor.nomansforest.tip.${t}`;

async function texts() {
  await change('appStoreVersions', version.id, { versionString: VERSION, copyright: '2026 Tero Rönkkö', releaseType: 'AFTER_APPROVAL' });
  await change('appInfos', info.id, undefined, { primaryCategory: ref('appCategories', 'GAMES'), primarySubcategoryOne: ref('appCategories', 'GAMES_STRATEGY'), primarySubcategoryTwo: ref('appCategories', 'GAMES_SIMULATION') });
  const names = await get(`appInfos/${info.id}/appInfoLocalizations`); // the name first: a new language needs it
  for (const l of LOCALES) {
    const a = { name: "No Man's Forest", subtitle: text(l, 'subtitle.txt'), privacyPolicyUrl: SITE + 'privacy.html' + (l === 'fi' ? '#suomi' : '') }, was = names.find(x => x.attributes.locale === l);
    was ? await change('appInfoLocalizations', was.id, a) : await make('appInfoLocalizations', { locale: l, ...a }, { appInfo: ref('appInfos', info.id) });
  }
  const now = await localizations();
  for (const l of LOCALES) {
    const a = { description: description(l), keywords: text(l, 'keywords.txt'), promotionalText: text(l, 'promotional_text.txt'), supportUrl: SITE }, was = now.find(x => x.attributes.locale === l);
    was ? await change('appStoreVersionLocalizations', was.id, a) : await make('appStoreVersionLocalizations', { locale: l, ...a }, { appStoreVersion: ref('appStoreVersions', version.id) });
  }
  const notes = { notes: reviewNotes(), demoAccountRequired: false, contactFirstName: e.ASC_REVIEW_FIRST_NAME, contactLastName: e.ASC_REVIEW_LAST_NAME, contactEmail: e.ASC_REVIEW_EMAIL, contactPhone: e.ASC_REVIEW_PHONE };
  const detail = await maybe(`appStoreVersions/${version.id}/appStoreReviewDetail`);
  detail ? await change('appStoreReviewDetails', detail.id, notes) : await make('appStoreReviewDetails', notes, { appStoreVersion: ref('appStoreVersions', version.id) });
  console.log('texts, category and review notes');
}

async function pictures() {
  await Promise.all((await localizations()).filter(l => LOCALES.includes(l.attributes.locale)).map(async l => {
    const sets = await get(`appStoreVersionLocalizations/${l.id}/appScreenshotSets`);
    for (const [device, type] of Object.entries(DEVICES)) {
      const shots = files(l.attributes.locale, device);
      if (!shots.length) throw new Error(`no pictures: ${l.attributes.locale}/${device}`);
      const set = sets.find(x => x.attributes.screenshotDisplayType === type) ?? await make('appScreenshotSets', { screenshotDisplayType: type }, { appStoreVersionLocalization: ref('appStoreVersionLocalizations', l.id) });
      for (const old of await get(`appScreenshotSets/${set.id}/appScreenshots`)) await call('DELETE', `appScreenshots/${old.id}`);
      const ids = [];
      for (const f of shots) ids.push(await picture('appScreenshots', { appScreenshotSet: ref('appScreenshotSets', set.id) }, f));
      await call('PATCH', `appScreenshotSets/${set.id}/relationships/appScreenshots`, { data: ids.map(id => ({ type: 'appScreenshots', id })) });
      console.log('pictures', l.attributes.locale, device, ids.length);
    }
  }));
}

const lands = async () => (await all('territories?limit=200')).map(t => t.id);
async function record() { // free, and everywhere but China
  if (!(await maybe(`appPriceSchedules/${APP}/manualPrices`))?.length) {
    const free = (await all(`apps/${APP}/appPricePoints?filter[territory]=FIN&limit=200`)).find(p => +p.attributes.customerPrice === 0);
    await call('POST', 'appPriceSchedules', { data: { type: 'appPriceSchedules', relationships: { app: ref('apps', APP), baseTerritory: ref('territories', 'FIN'), manualPrices: { data: [{ type: 'appPrices', id: '${p}' }] } } },
      included: [{ type: 'appPrices', id: '${p}', attributes: { startDate: null }, relationships: { appPricePoint: ref('appPricePoints', free.id) } }] });
    console.log('price: free');
  }
  if (!await maybe(`apps/${APP}/appAvailabilityV2`)) {
    const every = await lands();
    await call('POST', 'v2/appAvailabilities', { data: { type: 'appAvailabilities', attributes: { availableInNewTerritories: true }, relationships: { app: ref('apps', APP), territoryAvailabilities: { data: every.map(t => ({ type: 'territoryAvailabilities', id: `\${${t}}` })) } } },
      included: every.map(t => ({ type: 'territoryAvailabilities', id: `\${${t}}`, attributes: { available: !NOT_IN.includes(t) }, relationships: { territory: ref('territories', t) } })) });
    console.log('available in', every.length - NOT_IN.length, 'countries');
  }
}

const draft = async () => (await get(`reviewSubmissions?filter[app]=${APP}&filter[platform]=${PLATFORM}&filter[state]=READY_FOR_REVIEW`))[0];
/** Puts into a submission what is not in it yet. */
async function into(open, name, type, id) {
  const inside = ((await call('GET', `reviewSubmissions/${open.id}/items?include=appStoreVersion,inAppPurchaseVersion`)).included ?? []).map(x => x.id);
  if (!inside.includes(id)) await make('reviewSubmissionItems', undefined, { reviewSubmission: ref('reviewSubmissions', open.id), [name]: ref(type, id) });
}
/** They go to review once, with the phone version. */
async function tipsInto(open) {
  for (const tip of await all(`apps/${APP}/inAppPurchasesV2`)) await into(open, 'inAppPurchaseVersion', 'inAppPurchaseVersions', (await get(`v2/inAppPurchases/${tip.id}/versions`))[0].id);
}

async function tips() {
  // In a draft submission their words are locked: they are taken out of it for the while.
  const open = MAC ? undefined : await draft();
  let taken = 0;
  if (open) for (const item of (await call('GET', `reviewSubmissions/${open.id}/items?include=inAppPurchaseVersion`)).data)
    if (item.relationships.inAppPurchaseVersion?.data) { await call('DELETE', `reviewSubmissionItems/${item.id}`); taken++; }
  try { await writeTips(); } finally { if (taken) { await tipsInto(open); console.log('tips back in the draft'); } }
}

async function writeTips() {
  const there = await all(`apps/${APP}/inAppPurchasesV2`), every = (await lands()).filter(t => !NOT_IN.includes(t));
  for (const [size, price, names] of TIPS) {
    const was = there.find(x => x.attributes.productId === tipId(size));
    const reviewNote = 'Start page > Support. An optional tip; any of the three opens the same four outfits for the soldiers and the page "Your men" (names and faces).';
    const tip = was ?? await make('inAppPurchases', { name: names['en-US'], productId: tipId(size), inAppPurchaseType: 'NON_CONSUMABLE', familySharable: false, reviewNote }, { app: ref('apps', APP) }, 'v2');
    const own = { inAppPurchaseV2: ref('inAppPurchases', tip.id) }, now = await all(`v2/inAppPurchases/${tip.id}/inAppPurchaseLocalizations`);
    for (const l of LOCALES) {
      const a = { name: names[l], description: THANKS[l] }, was = now.find(x => x.attributes.locale === l);
      was ? await change('inAppPurchaseLocalizations', was.id, a) : await make('inAppPurchaseLocalizations', { locale: l, ...a }, own);
    }
    const shot = await maybe(`v2/inAppPurchases/${tip.id}/appStoreReviewScreenshot`);
    if (shot) await call('DELETE', `inAppPurchaseAppStoreReviewScreenshots/${shot.id}`);
    await picture('inAppPurchaseAppStoreReviewScreenshots', own, path.join(HERE, 'tips.jpg'));
    if (was) { // its price and countries stay as they are
      await call('PATCH', `v2/inAppPurchases/${tip.id}`, { data: { type: 'inAppPurchases', id: tip.id, attributes: { reviewNote } } });
      console.log('tip', size, 'words and picture', tip.id);
      continue;
    }
    const point = (await all(`v2/inAppPurchases/${tip.id}/pricePoints?filter[territory]=FIN&limit=8000`)).find(p => p.attributes.customerPrice === price);
    if (!point) throw new Error(`no price ${price}`);
    await call('POST', 'inAppPurchasePriceSchedules', { data: { type: 'inAppPurchasePriceSchedules', relationships: { inAppPurchase: ref('inAppPurchases', tip.id), baseTerritory: ref('territories', 'FIN'), manualPrices: { data: [{ type: 'inAppPurchasePrices', id: '${p}' }] } } },
      included: [{ type: 'inAppPurchasePrices', id: '${p}', attributes: { startDate: null }, relationships: { ...own, inAppPurchasePricePoint: ref('inAppPurchasePricePoints', point.id) } }] });
    await make('inAppPurchaseAvailabilities', { availableInNewTerritories: true }, { inAppPurchase: ref('inAppPurchases', tip.id), availableTerritories: { data: every.map(id => ({ type: 'territories', id })) } });
    console.log('tip', size, price, '€', tip.id);
  }
}

async function build(number) {
  const b = (await get(`builds?filter[app]=${APP}&filter[version]=${number}&filter[preReleaseVersion.platform]=${PLATFORM}&filter[preReleaseVersion.version]=${VERSION}`))[0];
  if (b?.attributes.processingState !== 'VALID') throw new Error(`build ${number} of ${VERSION} is not ready: ${b?.attributes.processingState}`);
  await call('PATCH', `appStoreVersions/${version.id}/relationships/build`, ref('builds', b.id));
  console.log('build', number);
}

async function declare() {
  const d = JSON.parse(text('declarations.json')), age = await get(`appInfos/${info.id}/ageRatingDeclaration`);
  await change('ageRatingDeclarations', age.id, d.ageRating);
  await change('apps', APP, { contentRightsDeclaration: d.contentRights });
  console.log('age rating and content rights');
}

/** Reads everything back; returns what is missing. */
async function state() {
  const missing = [], need = (ok, what) => { if (!ok) missing.push(what); };
  const v = (await get(`appStoreVersions/${version.id}`)).attributes, b = await maybe(`appStoreVersions/${version.id}/build`), app = (await get(`apps/${APP}`)).attributes;
  console.log(`version ${v.versionString} ${v.appVersionState} ${v.releaseType}, build ${b?.attributes.version ?? '-'} ${b?.attributes.processingState ?? ''}`);
  need(b?.attributes.processingState === 'VALID', 'build'); need(v.copyright, 'copyright'); need(app.contentRightsDeclaration, 'content rights');
  const now = await localizations();
  for (const l of LOCALES) {
    const at = now.find(x => x.attributes.locale === l);
    need(at?.attributes.description === description(l) && at.attributes.supportUrl, `texts ${l}`);
    if (!at) continue;
    const sets = await get(`appStoreVersionLocalizations/${at.id}/appScreenshotSets`);
    for (const [device, type] of Object.entries(DEVICES)) {
      const set = sets.find(x => x.attributes.screenshotDisplayType === type), shots = set ? await get(`appScreenshotSets/${set.id}/appScreenshots`) : [];
      need(shots.length && shots.length === files(l, device).length && shots.every(x => x.attributes.assetDeliveryState?.state === 'COMPLETE'), `pictures ${l} ${device} (${shots.map(x => x.attributes.assetDeliveryState?.state)})`);
    }
  }
  const age = (await get(`appInfos/${info.id}/ageRatingDeclaration`)).attributes, rating = (await get(`appInfos/${info.id}`)).attributes;
  need(age.violenceRealistic, 'age rating'); console.log('age rating', rating.appStoreAgeRating);
  need((await maybe(`appPriceSchedules/${APP}/manualPrices`))?.length, 'price'); need(await maybe(`apps/${APP}/appAvailabilityV2`), 'availability');
  const detail = await maybe(`appStoreVersions/${version.id}/appStoreReviewDetail`); need(detail?.attributes.notes && detail.attributes.contactPhone, 'review notes');
  const there = await all(`apps/${APP}/inAppPurchasesV2`);
  for (const [size] of TIPS) { const s = there.find(x => x.attributes.productId === tipId(size))?.attributes.state; console.log('tip', size, s); need(s && s !== 'MISSING_METADATA', `tip ${size}`); }
  for (const s of await get(`reviewSubmissions?filter[app]=${APP}`)) console.log('submission', s.id, s.attributes.platform, s.attributes.state);
  for (const page of ['', 'privacy.html']) need((await fetch(SITE + page)).ok, `page ${SITE}${page}`);
  return missing;
}

if (has('--live')) {
  if (version.attributes.appVersionState !== 'PREPARE_FOR_SUBMISSION') throw new Error(`the version cannot be changed: ${version.attributes.appVersionState}`);
  if (has('texts')) await texts();
  if (has('pictures')) await pictures();
  if (has('record')) await record();
  if (has('tips')) await tips();
  if (value('build')) await build(value('build'));
  if (has('declare')) await declare();
}
const missing = await state();
console.log(missing.length ? 'MISSING: ' + missing.join('; ') : 'all in place, except App Privacy, which only the web page shows');
if (has('--submit')) {
  if (missing.length) process.exit(1);
  const open = await draft() ?? await make('reviewSubmissions', { platform: PLATFORM }, { app: ref('apps', APP) });
  await into(open, 'appStoreVersion', 'appStoreVersions', version.id);
  if (!MAC) await tipsInto(open);
  console.log('sent:', (await change('reviewSubmissions', open.id, { submitted: true })).data.attributes.state, open.id);
}
