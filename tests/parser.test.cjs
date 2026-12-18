const test = require('node:test');
const assert = require('node:assert/strict');
const parse = require('../extract-consumption.js');

const fixture = `Your month-to-date consumption
$1,234.56
Internal USD cost across 2 enterprises with consumption
Month-to-date consumption by enterprise
Example Enterprise (EMU)
EMU account
GitHub login demo-emu
$1,200.00 internal cost
1.20% consumed
Monthly limit (not a budget)
$100,000.00
Example Organization
GitHub.com account
GitHub login demo-user
$34.56 internal cost
0.04% consumed
Monthly limit (not a budget)
$100,000.00`;

test('reads both synthetic accounts, dollar amounts, limits and percentages', () => {
  const value = parse(fixture);
  assert.equal(value.ok, true);
  assert.equal(value.total, 1234.56);
  assert.equal(value.accounts.length, 2);
  assert.deepEqual(value.accounts[0], { name: 'Example Enterprise (EMU)', kind: 'EMU account', login: 'demo-emu', cost: 1200, limit: 100000, percent: 1.20 });
  assert.equal(value.accounts[1].cost, 34.56);
  assert.equal(value.accounts[1].percent, 0.04);
});
test('ignores blank lines, CRLF and non-breaking spaces', () => assert.equal(parse(fixture.replace(/\n/g, '\r\n\r\n').replace(/ /g, '\u00a0')).ok, true));
test('does not treat an authentication page as zero consumption', () => assert.equal(parse('Microsoft\nSign in\nNext').ok, false));
test('rejects an account with an absent monthly limit', () => assert.equal(parse(fixture.replace(/Monthly limit \(not a budget\)\n\$100,000\.00$/, '')).ok, false));
test('rejects a partial page while one of the accounts is still loading', () => assert.equal(parse(fixture.slice(0, fixture.indexOf('\nExample Organization'))).ok, false));
test('rejects a total that does not agree with account costs', () => assert.equal(parse(fixture.replace('$1,234.56', '$9,999.00')).reason, 'total-mismatch'));
test('accepts a zero amount without inventing minimum consumption', () => {
  const zero = fixture.replace('$1,234.56', '$0.00').replace('$1,200.00', '$0.00').replace('$34.56', '$0.00').replace('1.20%', '0.00%').replace('0.04%', '0.00%');
  const value = parse(zero); assert.equal(value.ok, true); assert.equal(value.total, 0);
});
test('supports more than two enterprises without hard-coded account names', () => {
  const extra = fixture.replace('$1,234.56', '$1,244.56').replace('across 2', 'across 3') + '\nexample-enterprise\nGitHub.com account\nGitHub login sample-user\n$10.00 internal cost\n1.00% consumed\nMonthly limit (not a budget)\n$1,000.00';
  const value = parse(extra); assert.equal(value.ok, true); assert.equal(value.accounts[2].name, 'example-enterprise');
});
test('reads the new Standard limit label without inventing a dollar limit', () => {
  const value = parse(fixture.replaceAll('$100,000.00', 'Standard'));
  assert.equal(value.ok, true);
  assert.equal(value.total, 1234.56);
  assert.equal(value.accounts.length, 2);
  for (const account of value.accounts) {
    assert.equal(account.limit, null);
    assert.equal(account.limitLabel, 'Standard');
  }
});
test('supports a mixture of numeric and Standard limits', () => {
  const value = parse(fixture.replace('$100,000.00', 'Standard'));
  assert.equal(value.ok, true);
  assert.equal(value.accounts[0].limitLabel, 'Standard');
  assert.equal(value.accounts[1].limit, 100000);
});
test('rejects unknown limit labels and partially loaded Standard accounts', () => {
  assert.equal(parse(fixture.replaceAll('$100,000.00', 'Loading')).ok, false);
  assert.equal(parse(fixture.replaceAll('$100,000.00', 'Standard').replace('1.20% consumed', '')).ok, false);
  assert.equal(parse(fixture.replaceAll('$100,000.00', 'Standard Plus')).ok, false);
});
test('Standard limit pages still reject missing accounts and mismatched totals', () => {
  const standard = fixture.replaceAll('$100,000.00', 'Standard');
  assert.equal(parse(standard.slice(0, standard.indexOf('\nExample Organization'))).reason, 'incomplete-accounts');
  assert.equal(parse(standard.replace('$1,234.56', '$9,999.00')).reason, 'total-mismatch');
});
test('returns reason login for Sign in and Sign in with Microsoft pages', () => {
  assert.deepEqual(parse('GitHub Copilot\nSign in\nUse your corporate account'), { ok: false, reason: 'login' });
  assert.deepEqual(parse('GitHub Copilot\nSign in with Microsoft'), { ok: false, reason: 'login' });
});
test('treats page showing both Loading... and Sign in as missing-section', () => {
  assert.deepEqual(parse('Loading...\nSign in'), { ok: false, reason: 'missing-section' });
});
test('returns missing-section when consumption section is absent without Sign in', () => {
  assert.deepEqual(parse('GitHub Copilot\nUnexpected maintenance banner'), { ok: false, reason: 'missing-section' });
});

function el(tag, attrs = {}, children = [], text = null) {
  return {
    nodeType: 1,
    tagName: tag.toUpperCase(),
    childNodes: text != null ? [{ nodeType: 3, nodeValue: text }] : children,
    getAttribute(name) { return Object.prototype.hasOwnProperty.call(attrs, name) ? attrs[name] : null; },
    hidden: Boolean(attrs.hidden),
    style: attrs.style || {}
  };
}

test('parses colon and split-line GitHub login and Monthly limit formats', () => {
  const variant = `Your month-to-date consumption: $120.50
Month-to-date consumption by enterprise
Enterprise A
EMU account
GitHub login:
alice_1
$100.00 internal cost
10.00% consumed
Monthly limit (not a budget): $1,000.00
Enterprise B
GitHub.com account
GitHub login: bob-2
$20.50 internal cost
5.00% consumed
Monthly limit (not a budget): Standard`;
  const value = parse(variant);
  assert.equal(value.ok, true);
  assert.equal(value.total, 120.50);
  assert.equal(value.accounts.length, 2);
  assert.equal(value.accounts[0].login, 'alice_1');
  assert.equal(value.accounts[0].limit, 1000);
  assert.equal(value.accounts[1].login, 'bob-2');
  assert.equal(value.accounts[1].limitLabel, 'Standard');
});

test('parseDocument extracts structured DOM/ARIA cards when innerText is empty and skips hidden nodes', () => {
  const doc = {
    body: {
      nodeType: 1,
      tagName: 'BODY',
      innerText: '',
      getAttribute() { return null; },
      childNodes: [
        el('div', { 'aria-label': 'Your month-to-date consumption' }, [el('span', {}, [], '$42.00')]),
        el('section', { 'aria-label': 'Month-to-date consumption by enterprise' }, [
          el('script', {}, [], 'GitHub login fake-hidden $999.00 internal cost'),
          el('div', { 'aria-hidden': 'true' }, [], 'GitHub login aria-hidden-user'),
          el('div', { style: { display: 'none' } }, [], 'GitHub login display-none-user'),
          el('article', {}, [
            el('h3', {}, [], 'Structured Enterprise'),
            el('span', {}, [], 'EMU account'),
            el('span', { 'aria-label': 'GitHub login struct-user' }),
            el('span', {}, [], '$42.00 internal cost'),
            el('span', {}, [], '4.20% consumed'),
            el('span', {}, [], 'Monthly limit (not a budget)'),
            el('span', {}, [], '$1,000.00')
          ])
        ])
      ]
    }
  };
  const value = parse.parseDocument(doc);
  assert.equal(value.ok, true);
  assert.equal(value.total, 42);
  assert.equal(value.accounts.length, 1);
  assert.equal(value.accounts[0].login, 'struct-user');
});

test('parseDocument detects visible password login form and avoids overriding loading or total-mismatch', () => {
  const loginDoc = {
    body: {
      nodeType: 1, tagName: 'BODY', innerText: '', getAttribute() { return null; },
      childNodes: [el('form', { action: '/session/login' }, [el('input', { type: 'password' })])]
    }
  };
  assert.deepEqual(parse.parseDocument(loginDoc), { ok: false, reason: 'login' });

  const loadingWithForm = {
    body: {
      nodeType: 1, tagName: 'BODY', innerText: 'Loading...', getAttribute() { return null; },
      childNodes: [el('div', {}, [], 'Loading...'), el('input', { type: 'password' })]
    }
  };
  assert.deepEqual(parse.parseDocument(loadingWithForm), { ok: false, reason: 'missing-section' });

  const mismatchDoc = {
    body: {
      nodeType: 1, tagName: 'BODY',
      innerText: fixture.replace('$1,234.56', '$9,999.00'),
      getAttribute() { return null; },
      childNodes: []
    }
  };
  assert.equal(parse.parseDocument(mismatchDoc).reason, 'total-mismatch');
});

const redesignedFixture = `My token consumption
Data retrieved Dec 18, 2026, 10:56 AM
Microsoft Confidential

Your month-to-date GitHub Copilot consumption

$225.74

Internal USD cost across 5 GitHub enterprise accounts

GitHub Copilot spend
Gemini
$136.31
MAI Code
$48.01
Avocet
$13.83
Sol
$1.75
Other
$0.49

Partial coverage.

Chart based on prior day data

Open My AI Spend across surfaces
Month-to-date consumption by GitHub enterprise
microsoft (EMU)

GitHub login andylu_microsoft

EMU account
$187.22 internal cost
1.87% consumed

Monthly limit (not a budget)

$10,000.00
microsoftcopilot

GitHub login andylu1988

GitHub.com account
$38.52 internal cost
0.39% consumed

Monthly limit (not a budget)

$10,000.00
microsoftopensource

GitHub login andylu1988

GitHub.com account
$0.00 internal cost
0.00% consumed

Monthly limit (not a budget)

$10,000.00
microsoft.ghe.com

GitHub login andylu

Shared Proxima stamp

Proxima account
$0.00 internal cost
0.00% consumed

Monthly limit (not a budget)

$10,000.00
msft.ghe.com

GitHub login andylu

Dedicated Proxima stamp

Proxima account
$0.00 internal cost
0.00% consumed

Monthly limit (not a budget)

$10,000.00`;

test('parses redesigned page with Proxima accounts, stamps, and T-1 model spend', () => {
  const value = parse(redesignedFixture);
  assert.equal(value.ok, true);
  assert.equal(value.total, 225.74);
  assert.equal(value.dataRetrievedLabel, 'Dec 18, 2026, 10:56 AM');
  assert.equal(value.accounts.length, 5);
  assert.deepEqual(value.accounts[0], {
    name: 'microsoft (EMU)',
    login: 'andylu_microsoft',
    kind: 'EMU account',
    cost: 187.22,
    limit: 10000,
    percent: 1.87
  });
  assert.deepEqual(value.accounts[3], {
    name: 'microsoft.ghe.com',
    login: 'andylu',
    kind: 'Proxima account',
    cost: 0,
    limit: 10000,
    percent: 0,
    stamp: 'Shared Proxima stamp'
  });
  assert.deepEqual(value.accounts[4], {
    name: 'msft.ghe.com',
    login: 'andylu',
    kind: 'Proxima account',
    cost: 0,
    limit: 10000,
    percent: 0,
    stamp: 'Dedicated Proxima stamp'
  });
  assert.equal(value.modelSpendPartialCoverage, true);
  assert.equal(value.modelSpendPriorDay, true);
  assert.deepEqual(value.models, [
    { name: 'Gemini', cost: 136.31 },
    { name: 'MAI Code', cost: 48.01 },
    { name: 'Avocet', cost: 13.83 },
    { name: 'Sol', cost: 1.75 },
    { name: 'Other', cost: 0.49 }
  ]);
});

test('parses redesigned page even when GitHub Copilot spend card is absent', () => {
  const withoutModels = redesignedFixture.replace(/GitHub Copilot spend[\s\S]*?Open My AI Spend across surfaces\n/, '');
  const value = parse(withoutModels);
  assert.equal(value.ok, true);
  assert.equal(value.total, 225.74);
  assert.equal(value.accounts.length, 5);
  assert.equal(value.models, undefined);
});

test('parses single-line model entries and ignores malformed model spend without failing main parse', () => {
  const singleLine = redesignedFixture.replace(/Gemini\n\$136\.31\nMAI Code\n\$48\.01/, 'Gemini $136.31\nMAI Code $48.01');
  const parsedSingle = parse(singleLine);
  assert.equal(parsedSingle.ok, true);
  assert.equal(parsedSingle.models.length, 5);
  assert.equal(parsedSingle.models[0].name, 'Gemini');
  assert.equal(parsedSingle.models[0].cost, 136.31);

  const duplicateModels = redesignedFixture.replace('Sol\n$1.75', 'Gemini\n$1.75');
  const parsedMalformed = parse(duplicateModels);
  assert.equal(parsedMalformed.ok, true);
  assert.equal(parsedMalformed.total, 225.74);
  assert.equal(parsedMalformed.models, undefined);
});

test('parseDocument extracts redesigned DOM structure with Proxima and model list', () => {
  const doc = {
    body: {
      nodeType: 1,
      tagName: 'BODY',
      innerText: '',
      getAttribute() { return null; },
      childNodes: [
        el('div', {}, [], 'Data retrieved Dec 18, 2026, 10:56 AM'),
        el('div', {}, [
          el('p', {}, [], 'Your month-to-date GitHub Copilot consumption'),
          el('p', {}, [], '$50.00'),
          el('p', {}, [], 'Internal USD cost across 1 GitHub enterprise accounts')
        ]),
        el('a', {}, [
          el('h3', {}, [], 'GitHub Copilot spend'),
          el('ul', {}, [
            el('li', {}, [el('span', {}, [], 'Gemini'), el('span', {}, [], '$30.00')]),
            el('li', {}, [el('span', {}, [], 'Other'), el('span', {}, [], '$5.00')])
          ]),
          el('p', {}, [], 'Partial coverage.'),
          el('p', {}, [], 'Chart based on prior day data')
        ]),
        el('h3', {}, [], 'Month-to-date consumption by GitHub enterprise'),
        el('article', {}, [
          el('h3', {}, [], 'microsoft.ghe.com'),
          el('p', {}, [], 'GitHub login andylu'),
          el('p', {}, [], 'Shared Proxima stamp'),
          el('span', {}, [], 'Proxima account'),
          el('span', {}, [], '$50.00 internal cost'),
          el('span', {}, [], '0.50% consumed'),
          el('p', {}, [], 'Monthly limit (not a budget)'),
          el('span', {}, [], '$10,000.00')
        ])
      ]
    }
  };
  const value = parse.parseDocument(doc);
  assert.equal(value.ok, true);
  assert.equal(value.total, 50);
  assert.equal(value.accounts[0].kind, 'Proxima account');
  assert.equal(value.accounts[0].stamp, 'Shared Proxima stamp');
  assert.equal(value.models.length, 2);
});

