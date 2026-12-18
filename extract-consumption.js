/* Read visible consumption content only. No cookies, tokens or hidden application state. */
(function () {
  'use strict';
  const money = '\\$\\s*([\\d,]+(?:\\.\\d{1,2})?)';
  const number = value => Number(String(value).replace(/,/g, ''));

  function matchLoginAt(lines, index) {
    const single = lines[index].match(/^GitHub login[:\s]+([a-zA-Z0-9_-]+)\s*$/i);
    if (single) return { login: single[1], contentStart: index + 1 };
    if (/^GitHub login\s*:?\s*$/i.test(lines[index]) && index + 1 < lines.length) {
      const next = lines[index + 1].match(/^([a-zA-Z0-9_-]+)$/);
      if (next) return { login: next[1], contentStart: index + 2 };
    }
    return null;
  }

  function parseModelSpend(lines, section) {
    const start = lines.findIndex((s, idx) => idx < section && /^GitHub Copilot spend$/i.test(s));
    if (start < 0) return null;
    const singleMoney = new RegExp('^(.+?)\\s+' + money + '$');
    const exactMoney = new RegExp('^' + money + '$');
    const terminator = /^(?:Partial coverage\.?|Chart based on prior day data|Open My AI Spend.*)$/i;
    const footnote = /^(?:Internal USD cost|Your month-to-date)/i;
    let partialCoverage = false;
    let priorDay = false;
    const models = [];
    const seen = new Set();
    let ended = false;
    for (let i = start + 1; i < section; i++) {
      const line = lines[i];
      if (/^Partial coverage\.?$/i.test(line)) { partialCoverage = true; ended = true; continue; }
      if (/^Chart based on prior day data$/i.test(line)) { priorDay = true; ended = true; continue; }
      if (terminator.test(line)) { ended = true; continue; }
      if (ended) continue;
      let name = '';
      let rawCost = null;
      const single = line.match(singleMoney);
      if (single) {
        name = single[1].trim();
        rawCost = single[2];
      } else if (i + 1 < section && !terminator.test(lines[i + 1])) {
        const nextMoney = lines[i + 1].match(exactMoney);
        if (nextMoney) {
          name = line.trim();
          rawCost = nextMoney[1];
          i++;
        }
      }
      if (!name || rawCost === null || name.startsWith('$') || footnote.test(name)) continue;
      const cost = number(rawCost);
      const key = name.toLowerCase();
      if (!Number.isFinite(cost) || cost < 0 || seen.has(key)) return null;
      seen.add(key);
      models.push({ name, cost });
    }
    if (!models.length) return null;
    return { models, partialCoverage, priorDay };
  }

  function parseText(raw) {
    const lines = String(raw || '').replace(/\u00a0/g, ' ').split(/\r?\n/).map(s => s.trim()).filter(Boolean);
    const text = lines.join('\n');
    const totalMatch = text.match(new RegExp('Your month-to-date(?:\\s+GitHub\\s+Copilot)?\\s+consumption\\s*:?\\s*' + money, 'i'));
    const section = lines.findIndex(s => /^Month-to-date consumption by (?:GitHub )?enterprise$/i.test(s));
    if (!totalMatch || section < 0) {
      const loading = lines.some(s => /^loading[.\u2026]*$/i.test(s));
      const signIn = !loading && lines.some(s => /^sign in(?:\s+with\s+microsoft)?$/i.test(s));
      return { ok: false, reason: signIn ? 'login' : 'missing-section' };
    }
    const accounts = [];
    const badge = /^(EMU account|GitHub\.com account|Proxima account)$/i;
    const stampPattern = /^((?:Shared|Dedicated)\s+Proxima\s+stamp)$/i;
    for (let i = section + 1; i < lines.length; i++) {
      const loginInfo = matchLoginAt(lines, i);
      if (!loginInfo) continue;
      let previous = i - 1;
      let kind = badge.test(lines[previous] || '') ? lines[previous--] : '';
      const name = lines[previous] || '';
      let end = loginInfo.contentStart;
      while (end < lines.length && !matchLoginAt(lines, end)) end++;
      const contentLines = lines.slice(loginInfo.contentStart, end);
      if (!kind) {
        const inlineBadge = contentLines.find(l => badge.test(l));
        if (inlineBadge) kind = inlineBadge;
      }
      const stampLine = contentLines.find(l => stampPattern.test(l));
      const content = contentLines.join('\n');
      const cost = content.match(new RegExp(money + '\\s*internal cost', 'i'));
      const limit = content.match(new RegExp('Monthly limit\\s*\\(not a budget\\)\\s*:?\\s*' + money, 'i'));
      const standardLimit = !limit && /Monthly limit\s*\(not a budget\)(?:\s*:\s*|\s*\n\s*|\s+)Standard(?:\n|$)/i.test(content);
      const percentage = content.match(/([\d,]+(?:\.\d+)?)\s*%\s*consumed/i);
      if (!name || !cost || (!limit && !standardLimit) || !percentage) return { ok: false, reason: 'incomplete-account' };
      const fallbackKind = name.includes('(EMU)') ? 'EMU account' : /\.ghe\.com$/i.test(name) ? 'Proxima account' : 'GitHub.com account';
      const account = { name, login: loginInfo.login, kind: kind || fallbackKind, cost: number(cost[1]), limit: limit ? number(limit[1]) : null, percent: number(percentage[1]) };
      if (standardLimit) account.limitLabel = 'Standard';
      if (stampLine) account.stamp = stampLine;
      accounts.push(account);
      i = end - 1;
    }
    if (!accounts.length) return { ok: false, reason: 'no-accounts' };
    const total = number(totalMatch[1]);
    if (!Number.isFinite(total) || accounts.some(a => !Number.isFinite(a.cost) || (a.limit === null ? a.limitLabel !== 'Standard' : !Number.isFinite(a.limit) || a.limit < 0) || !Number.isFinite(a.percent) || a.cost < 0 || a.percent < 0)) return { ok: false, reason: 'invalid-values' };
    if (new Set(accounts.map(a => a.name + '/' + a.login)).size !== accounts.length) return { ok: false, reason: 'duplicate-accounts' };
    const count = text.match(/across\s+(\d+)\s+(?:GitHub\s+)?enterprises?(?:\s+(?:accounts?|with consumption))?/i);
    if (count && Number(count[1]) !== accounts.length) return { ok: false, reason: 'incomplete-accounts' };
    if (Math.abs(total - accounts.reduce((sum, a) => sum + a.cost, 0)) > 0.02 + accounts.length * 0.01) return { ok: false, reason: 'total-mismatch' };
    const result = { ok: true, total, accounts };
    const retrievedLine = lines.slice(0, section).find(s => /^Data retrieved\s+(.+)$/i.test(s));
    if (retrievedLine) {
      const m = retrievedLine.match(/^Data retrieved\s+(.+)$/i);
      if (m) result.dataRetrievedLabel = m[1].trim();
    }
    const modelSpend = parseModelSpend(lines, section);
    if (modelSpend) {
      result.models = modelSpend.models;
      result.modelSpendPartialCoverage = modelSpend.partialCoverage;
      result.modelSpendPriorDay = modelSpend.priorDay;
    }
    return result;
  }

  function isHiddenElement(el) {
    if (!el) return true;
    const tag = String(el.tagName || '').toUpperCase();
    if (tag === 'SCRIPT' || tag === 'STYLE' || tag === 'NOSCRIPT' || tag === 'TEMPLATE') return true;
    if (el.hidden === true) return true;
    if (typeof el.getAttribute === 'function') {
      const hiddenAttr = el.getAttribute('hidden');
      if (hiddenAttr !== null && hiddenAttr !== undefined && hiddenAttr !== false) return true;
      if (String(el.getAttribute('aria-hidden') || '').toLowerCase() === 'true') return true;
    }
    if (el.style) {
      if (String(el.style.display || '').toLowerCase() === 'none') return true;
      if (String(el.style.visibility || '').toLowerCase() === 'hidden') return true;
    }
    if (typeof getComputedStyle === 'function' && typeof Element !== 'undefined' && el instanceof Element) {
      try {
        const cs = getComputedStyle(el);
        if (cs && (cs.display === 'none' || cs.visibility === 'hidden')) return true;
      } catch (_) {}
    }
    return false;
  }

  function collectStructuredState(node, lines, state) {
    if (!node) return;
    const nodeType = node.nodeType;
    if (nodeType === 3) {
      const value = String(node.nodeValue !== undefined ? node.nodeValue : (node.textContent || '')).replace(/\u00a0/g, ' ').trim();
      if (value) lines.push(value);
      return;
    }
    if (nodeType && nodeType !== 1) return;
    if (nodeType !== 1 && !node.tagName) return;
    if (isHiddenElement(node)) return;

    const tag = String(node.tagName || '').toUpperCase();
    const attr = name => (typeof node.getAttribute === 'function' ? node.getAttribute(name) : null);
    if (tag === 'INPUT' && String(attr('type') || node.type || '').toLowerCase() === 'password') state.hasAuthUi = true;
    if (tag === 'FORM' && /login/i.test(String(attr('action') || node.action || ''))) state.hasAuthUi = true;
    const aria = String(attr('aria-label') || '').trim();
    if (/sign\s+in/i.test(aria)) state.hasAuthUi = true;

    const rawText = typeof node.textContent === 'string'
      ? node.textContent.replace(/\u00a0/g, ' ').replace(/\s+/g, ' ').trim()
      : '';
    if (aria && aria.replace(/\s+/g, ' ').toLowerCase() !== rawText.toLowerCase()) {
      lines.push(aria);
    }

    const children = node.childNodes || node.children || [];
    if (children.length > 0) {
      for (let i = 0; i < children.length; i++) collectStructuredState(children[i], lines, state);
    } else if (typeof node.textContent === 'string') {
      const value = node.textContent.replace(/\u00a0/g, ' ').trim();
      if (value && value !== aria) lines.push(value);
    }
  }

  function parseDocument(doc) {
    const body = doc && doc.body ? doc.body : null;
    const primary = parseText(body && typeof body.innerText === 'string' ? body.innerText : '');
    if (primary.ok || (primary.reason !== 'missing-section' && primary.reason !== 'no-accounts' && primary.reason !== 'login')) {
      return primary;
    }
    if (!body) return primary;

    const lines = [];
    const state = { hasAuthUi: false };
    collectStructuredState(body, lines, state);
    const structured = parseText(lines.join('\n'));
    if (structured.ok) return structured;

    const loading = lines.some(s => /^loading[.\u2026]*$/i.test(s));
    if (state.hasAuthUi && !loading) return { ok: false, reason: 'login' };
    return structured.reason !== 'missing-section' ? structured : primary;
  }

  if (typeof module !== 'undefined' && module.exports) {
    parseText.parseDocument = parseDocument;
    module.exports = parseText;
    return;
  }
  if (location.hostname !== 'copilot.github.microsoft.com') return { ok: false, reason: 'login' };
  return parseDocument(document);
})();
