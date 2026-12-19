'use strict';
/* ---------- helpers ---------- */
const $ = (s, el = document) => el.querySelector(s);
const $$ = (s, el = document) => [...el.querySelectorAll(s)];
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const fmt = s => { s = Math.max(0, Math.round(s || 0)); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0'); };
const rng = seed => () => { seed |= 0; seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };

const P = {
  home: '<path d="M3 11l9-8 9 8v9a1 1 0 0 1-1 1h-5v-6h-6v6H4a1 1 0 0 1-1-1z"/>',
  library: '<path d="M5 4v16M10 4v16M15.5 5.5l4 14.2"/>',
  playlists: '<path d="M4 6h13M4 12h13M4 18h8M19 14v6M16 17h6"/>',
  charts: '<path d="M5 20V11M12 20V4M19 20v-6"/>',
  dsa: '<circle cx="12" cy="5" r="2"/><circle cx="5" cy="19" r="2"/><circle cx="19" cy="19" r="2"/><path d="M11 7l-5 10M13 7l5 10"/>',
  search: '<circle cx="11" cy="11" r="7"/><path d="M20 20l-4-4"/>',
  play: '<path class="f" d="M7 4.5v15l13-7.5z"/>',
  pause: '<rect class="f" x="6" y="4.5" width="4" height="15" rx="1"/><rect class="f" x="14" y="4.5" width="4" height="15" rx="1"/>',
  prev: '<path d="M6 5v14"/><path class="f" d="M19 5L9 12l10 7z"/>',
  next: '<path d="M18 5v14"/><path class="f" d="M5 5l10 7-10 7z"/>',
  repeat: '<path d="M17 2l4 4-4 4"/><path d="M3 11V9a3 3 0 0 1 3-3h15"/><path d="M7 22l-4-4 4-4"/><path d="M21 13v2a3 3 0 0 1-3 3H3"/>',
  heart: '<path d="M12 20s-7-4.5-7-10a4 4 0 0 1 7-2.5A4 4 0 0 1 19 10c0 5.5-7 10-7 10z"/>',
  more: '<circle class="f" cx="5" cy="12" r="1.6"/><circle class="f" cx="12" cy="12" r="1.6"/><circle class="f" cx="19" cy="12" r="1.6"/>',
  vol: '<path d="M4 9v6h4l5 4V5L8 9z"/><path d="M16.5 9a4 4 0 0 1 0 6"/>',
  up: '<path d="M6 15l6-6 6 6"/>', down: '<path d="M6 9l6 6 6-6"/>',
  plus: '<path d="M12 5v14M5 12h14"/>', upload: '<path d="M12 16V4M7 9l5-5 5 5M4 20h16"/>'
};
const ic = (n, c = '') => `<svg class="ic ${c}" viewBox="0 0 24 24" aria-hidden="true">${P[n]}</svg>`;

/* generated cover art: flat blue-family tiles, no image files needed */
const covers = {};
function coverUri(id) {
  if (covers[id]) return covers[id];
  const r = rng(id * 7919 + 13), h = 208 + Math.floor(r() * 24), t = Math.floor(r() * 3);
  let s = `<rect width='100' height='100' fill='hsl(${h},42%,${11 + r() * 5}%)'/>`;
  const c = (a) => `hsl(${h},85%,${52 + r() * 14}%)' opacity='${a}`;
  if (t === 0) for (let i = 0; i < 4; i++) s += `<circle cx='${36 + r() * 28}' cy='${36 + r() * 28}' r='${12 + i * 11}' fill='none' stroke='${c(.25 + i * .12)}' stroke-width='2'/>`;
  else if (t === 1) for (let i = 0; i < 9; i++) { const hh = 14 + r() * 60; s += `<rect x='${8 + i * 10}' y='${50 - hh / 2}' width='6' height='${hh}' rx='3' fill='${c(.35 + r() * .5)}'/>`; }
  else { s += `<path d='M0 ${40 + r() * 30}Q50 ${r() * 100} 100 ${30 + r() * 40}V100H0z' fill='${c(.35)}'/><circle cx='${20 + r() * 60}' cy='${18 + r() * 24}' r='${6 + r() * 9}' fill='${c(.8)}'/>`; }
  const enc = encodeURIComponent(`<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100'>${s}</svg>`).replace(/'/g, '%27').replace(/\(/g, '%28').replace(/\)/g, '%29');
  return covers[id] = `url('data:image/svg+xml,${enc}')`;
}
const coverVer = {};
const coverImg = s => s.hasCover ? `url('/api/songs/${s.id}/cover?v=${coverVer[s.id] || 0}')` : coverUri(s.id);
const cover = (s, cls = '') => `<div class="cover ${cls}" style="background-image:${coverImg(s)}"></div>`;

/* waveform: deterministic per song, doubles as the seek bar */
function waveHTML(id, n = 72) {
  const r = rng(id * 104729 + 7), ph = r() * 6, bars = [];
  for (let i = 0; i < n; i++) { const e = Math.abs(Math.sin(i * .13 + ph) * .55 + Math.sin(i * .41 + ph * 2) * .25) + r() * .35; bars.push(`<i style="height:${Math.max(12, Math.min(100, 18 + e * 70))}%"></i>`); }
  const b = bars.join('');
  return `<div class="wave-layer">${b}</div><div class="wave-layer wave-fill">${b}</div>`;
}

async function api(path, o = {}) {
  const isForm = o.body instanceof FormData;
  let r;
  try {
    r = await fetch('/api' + path, { method: o.method || 'GET', headers: o.body && !isForm ? { 'Content-Type': 'application/json' } : {}, body: o.body ? (isForm ? o.body : JSON.stringify(o.body)) : undefined });
  } catch { throw new Error('Cannot reach the SonicFlow server. Start the SonicFlow.Web project and refresh.'); }
  if (!r.ok) {
    let m = 'Something went wrong (' + r.status + ').'; try { m = (await r.json()).error || m; } catch { }
    if (r.status === 401 && !path.startsWith('/auth')) { showAuth(); m = 'Please log in.'; }
    const err = new Error(m); err.status = r.status; throw err;
  }
  return r.status === 204 ? null : r.json();
}
let toastT;
function toast(m) { const t = $('#toast'); t.textContent = m; t.classList.add('show'); clearTimeout(toastT); toastT = setTimeout(() => t.classList.remove('show'), 3200); }

/* ---------- state ---------- */
const S = { user: null, view: 'home', songs: [], playlists: [], total: 0, cur: null, repeat: false, q: '', sort: 'title-avl', plId: null, dsa: 'list', tk: 0, ms: { algo: 'merge', field: 'title', run: null, i: 0, timer: null } };
const audio = new Audio();
audio.preload = 'auto';

const NAV = [['home', 'Home'], ['library', 'Library'], ['playlists', 'Playlists'], ['charts', 'Top charts'], ['dsa', 'DSA visualizer']];
const rowsOf = list => list.map(s => s.Id ?? s.id);

/* ---------- shell ---------- */
function paintShell() {
  $('#nav').innerHTML = NAV.map(([v, l]) => `<button class="nav-item ${S.view === v ? 'on' : ''}" data-act="nav" data-view="${v}">${ic(v)}<span>${l}</span></button>`).join('');
  $('.btn-line').innerHTML = ic('upload') + '<span>Import songs</span>';
  $('#count').textContent = S.total + (S.total === 1 ? ' song' : ' songs');
  $('#me').innerHTML = S.user ? `<span class="av">${esc(S.user.username[0].toUpperCase())}</span><b>${esc(S.user.username)}</b><button class="link" data-act="logout">Log out</button>` : '';
}
async function refreshMeta() {
  [S.playlists, S.songs] = await Promise.all([api('/playlists'), api('/songs')]);
  S.total = S.songs.length; paintShell();
}
function go(view, plId = null) {
  S.view = view; S.plId = plId; closeNP(); stopSortTimer(); paintShell(); render();
}
async function render() {
  const tk = ++S.tk, main = $('#main');
  try {
    const html = await ({ home: vHome, library: vLibrary, playlists: vPlaylists, charts: vCharts, dsa: vDsa }[S.view])();
    if (tk !== S.tk) return;
    main.innerHTML = html;
    if (S.view === 'library') loadRows();
    if (S.view === 'dsa') afterDsa();
    $$('.wave', main).forEach(w => { if (!w.dataset.id) return; w.innerHTML = waveHTML(+w.dataset.id); });
  } catch (e) { main.innerHTML = `<div class="empty"><h2>Can't load this page</h2><p>${esc(e.message)}</p></div>`; }
}

/* ---------- rows ---------- */
const eqMark = '<span class="eq"><i></i><i></i><i></i></span>';
function songRow(s, i, o = {}) {
  const cur = S.cur && S.cur.id === s.id;
  return `<div class="row ${cur ? 'cur' : ''}" data-act="play" data-id="${s.id}" data-pl="${o.pl ?? ''}">
    <div class="n"><span class="num">${cur ? eqMark : i + 1}</span><span class="pp">${ic('play', 'f')}</span></div>
    <div class="t">${cover(s)}<div style="min-width:0"><b>${esc(s.title)}</b><small>${esc(s.artist)}</small></div></div>
    <span class="al">${esc(s.album)}</span>
    <button class="icon-btn sm fav ${s.isFavourite ? 'on' : ''}" data-act="fav" data-id="${s.id}" aria-label="Favourite">${ic('heart')}</button>
    <span class="d">${fmt(s.durationSeconds)}</span>
    <button class="icon-btn sm" data-act="menu" data-id="${s.id}" data-pl="${o.pl ?? ''}" aria-label="More">${ic('more')}</button>
  </div>`;
}
const rowHead = '<div class="row row-head"><span></span><span>Title</span><span>Album</span><span></span><span style="text-align:right">Time</span><span></span></div>';
const importEmpty = (t = 'Your library is empty', p = 'Drop audio files anywhere on this page, or pick them from your computer.') =>
  `<div class="empty" id="drop"><div class="wave" data-id="3"></div><h2>${t}</h2><p>${p}</p><button class="btn-blue" data-act="import">${ic('upload')} Import songs</button></div>`;

/* ---------- views ---------- */
async function vHome() {
  const [hist, top] = await Promise.all([api('/history'), api('/charts')]);
  const h = new Date().getHours(), greet = h < 5 ? 'Still up' : h < 12 ? 'Good morning' : h < 18 ? 'Good afternoon' : 'Good evening';
  if (!S.total) return `<h1>${greet}</h1><p class="sub">Let's get some music in here.</p><div style="margin-top:28px">${importEmpty()}</div>`;
  const last = hist[0] || S.songs[0];
  const seen = new Set(), recent = hist.filter(s => !seen.has(s.id) && seen.add(s.id)).slice(0, 10);
  return `<h1>${greet}</h1><p class="sub">${S.total} ${S.total === 1 ? 'song' : 'songs'} in your library</p>
  <div class="hero">${cover(last)}<div style="min-width:0">
    <p class="sub" style="margin:0 0 6px">${hist[0] ? 'Pick up where you left off' : 'Start with the first song in your library'}</p>
    <h2>${esc(last.title)}</h2><span class="sub" style="margin:0">${esc(last.artist)}</span>
    <div class="wave" data-id="${last.id}"></div>
    <div class="hero-act"><button class="btn-blue" data-act="play" data-id="${last.id}">${ic('play', 'f')} Play</button><button class="btn-line" data-act="nav" data-view="library">Browse library</button></div>
  </div></div>
  ${recent.length > 1 ? `<h2>Recently played</h2><div class="shelf">${recent.map(s => `<button class="tile" data-act="play" data-id="${s.id}">${cover(s)}<b>${esc(s.title)}</b><span>${esc(s.artist)}</span></button>`).join('')}</div>` : ''}
  ${top.length && top[0].playCount ? `<h2>Most played</h2><div class="rows">${top.filter(s => s.playCount).slice(0, 5).map((s, i) => songRow(s, i)).join('')}</div>` : ''}`;
}

async function vLibrary() {
  if (!S.total) return `<h1>Library</h1><div style="margin-top:26px">${importEmpty()}</div>`;
  return `<div class="page-top"><div><h1>Library</h1><p class="sub" id="lib-sub"></p></div>
    <div class="tools"><label class="field">${ic('search')}<input id="q" placeholder="Title, artist or album" value="${esc(S.q)}" aria-label="Search"></label>
    <label class="field"><select id="sort" aria-label="Sort">
      ${[['title-avl', 'Title (AVL tree)'], ['title-merge', 'Title (merge sort)'], ['title-quick', 'Title (quick sort)'], ['artist-merge', 'Artist (merge sort)'], ['artist-quick', 'Artist (quick sort)']].map(([v, l]) => `<option value="${v}" ${S.sort === v ? 'selected' : ''}>${l}</option>`).join('')}
    </select></label></div></div>${rowHead}<div class="rows" id="rows"></div>`;
}
async function loadRows() {
  const box = $('#rows'); if (!box) return;
  try {
    S.songs = await api(`/songs?sort=${S.sort}&q=${encodeURIComponent(S.q)}`);
    box.innerHTML = S.songs.length ? S.songs.map((s, i) => songRow(s, i)).join('') : '<p class="note">No songs match your search.</p>';
    $('#lib-sub').textContent = S.songs.length + (S.songs.length === 1 ? ' song' : ' songs') + (S.q ? ` matching "${S.q}"` : '');
  } catch (e) { toast(e.message); }
}

async function vPlaylists() {
  if (S.plId == null) {
    return `<div class="page-top"><div><h1>Playlists</h1><p class="sub">Songs play in the order you add them.</p></div><button class="btn-blue" data-act="pl-new">${ic('plus')} New playlist</button></div>` +
      (S.playlists.length ? `<div class="pl-list">${S.playlists.map(p => `<button class="pl-card" data-act="pl-open" data-id="${p.id}"><b>${esc(p.name)}</b><span>${p.count} ${p.count === 1 ? 'song' : 'songs'}</span></button>`).join('')}</div>` : '<div class="empty"><h2>No playlists yet</h2><p>Create one, then add songs from the ⋯ menu in your library.</p></div>');
  }
  const p = await api('/playlists/' + S.plId);
  return `<div class="page-top"><div><h1>${esc(p.name)}</h1><p class="sub">${p.songs.length} ${p.songs.length === 1 ? 'song' : 'songs'}</p></div>
    <div class="tools">${p.songs.length ? `<button class="btn-blue" data-act="play" data-id="${p.songs[0].id}" data-pl="${p.id}">${ic('play', 'f')} Play</button>` : ''}<button class="btn-line" data-act="pl-del" data-id="${p.id}">Delete playlist</button></div></div>
    ${p.songs.length ? rowHead + `<div class="rows">${p.songs.map((s, i) => songRow(s, i, { pl: p.id })).join('')}</div>` : '<div class="empty"><h2>This playlist is empty</h2><p>Open the ⋯ menu on any song in your library and choose Add to playlist.</p></div>'}`;
}

async function vCharts() {
  const top = (await api('/charts')).filter(s => s.playCount > 0);
  if (!top.length) return `<h1>Top charts</h1><p class="sub">Your ten most played songs.</p><div class="empty" style="margin-top:26px"><h2>Nothing to rank yet</h2><p>Play a few songs and they will show up here.</p></div>`;
  const max = top[0].playCount;
  return `<h1>Top charts</h1><p class="sub">Your ten most played songs.</p><div class="rows" style="margin-top:24px">${top.map((s, i) => `
    <div class="chart-row" data-act="play" data-id="${s.id}"><span class="rank">${i + 1}</span>${cover(s)}
    <div style="min-width:0"><b style="font-weight:600;display:block;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(s.title)}</b><small style="color:var(--mute)">${esc(s.artist)}</small></div>
    <div class="bar"><i style="width:${Math.max(4, s.playCount / max * 100)}%"></i></div><span class="plays">${s.playCount} ${s.playCount === 1 ? 'play' : 'plays'}</span></div>`).join('')}</div>`;
}

/* ---------- DSA visualizer ---------- */
const DSA = {
  list: ['Linked list', 'The ring behind Next and Previous. The last song points back to the first, so repeat mode can wrap around.', [['Next / Previous', 'O(1)'], ['Insert at ends', 'O(1)'], ['Search', 'O(n)']]],
  stack: ['Stack', 'Listening history. The song you played last sits on top.', [['Push / Pop / Peek', 'O(1)']]],
  queue: ['Queue', 'Play Next. The first song you add is the first to play.', [['Enqueue / Dequeue', 'O(1)']]],
  hash: ['Hash table', 'Finds a song by its ID. When two IDs land in the same bucket they are chained in a list (shown in blue).', [['Insert / search / delete', 'O(1) average'], ['Worst case', 'O(n)']]],
  avl: ['AVL tree', 'Your library ordered by title. Rotations keep the tree balanced after every change. The tree is drawn sideways, root at the left.', [['Insert / delete / search', 'O(log n)'], ['In-order traversal', 'O(n)']]],
  heap: ['Max heap', 'Top charts. The most played song is always the root.', [['Peek', 'O(1)'], ['Insert / extract', 'O(log n)']]],
  sort: ['Sorting', 'Runs on up to 16 songs from your library so every step is easy to follow.', null]
};
async function vDsa() {
  const d = DSA[S.dsa];
  const tabs = Object.entries(DSA).map(([k, v]) => `<button class="tab ${S.dsa === k ? 'on' : ''}" data-act="dsa-tab" data-id="${k}">${v[0]}</button>`).join('');
  const head = `<h1>DSA visualizer</h1><p class="sub">Live state of the structures running inside SonicFlow.</p><div class="tabs" style="margin-top:20px">${tabs}</div>`;
  if (S.dsa === 'sort') return head + sortShell();
  const data = await api('/dsa/' + S.dsa);
  return head + `<div class="dsa"><div class="stage"><p class="explain">${d[1]}</p><div class="canvas">${drawDsa(S.dsa, data)}</div></div>
    <div class="steps-box"><h3>Recent steps</h3>${stepsHTML(data.steps)}</div>
    <div class="cx">${d[2].map(([a, b]) => `<dl><dt>${a}</dt><dd>${b}</dd></dl>`).join('')}</div></div>`;
}
const stepsHTML = (steps, now = -1) => steps.length ? `<ol class="steps">${steps.map((s, i) => `<li class="${i === (now < 0 ? steps.length - 1 : now) ? 'now' : ''}">${esc(s)}</li>`).join('')}</ol>` : '<p class="note" style="padding:0">Nothing has happened yet. Play something and come back.</p>';
const emptyViz = t => `<p class="note">${t}</p>`;
const box = (s, hot, tag) => `<div class="box ${hot ? 'hot' : ''}"><b>${esc(s.title)}</b><small>${esc(s.artist)}</small></div>`;

function drawDsa(k, d) {
  if (k === 'stack') return d.items.length ? `<div class="chain">${d.items.slice(0, 7).map((s, i) => (i === 0 ? '<span class="tag">top</span>' : '') + box(s, i === 0)).join('')}${d.items.length > 7 ? `<span class="tag">+${d.items.length - 7} more below</span>` : ''}</div>` : emptyViz('The history stack is empty.');
  if (k === 'queue') return d.items.length ? `<div class="chain h">${d.items.slice(0, 6).map((s, i) => (i ? '<span class="arrow">›</span>' : '<span class="tag">front</span>') + box(s, i === 0)).join('')}${d.items.length > 6 ? `<span class="tag">+${d.items.length - 6} more</span>` : ''}</div>` : emptyViz('Nothing is queued. Use ⋯ then Play next on a song.');
  if (k === 'hash') { const m = Math.max(1, ...d.buckets); return `<div style="width:100%"><div class="hash">${d.buckets.map(n => `<i class="${n > 1 ? 'c' : ''}" style="height:${n ? 12 + n / m * 88 : 2}%" title="${n} in bucket"></i>`).join('')}</div>
    <div class="metrics"><div>${d.count}<small>songs</small></div><div>${d.capacity}<small>buckets</small></div><div>${d.loadFactor}<small>load factor</small></div><div>${d.collisions}<small>collisions</small></div></div></div>`; }
  if (k === 'avl') return d.lines.length ? `<div style="width:100%"><div class="avl">${d.lines.map(l => { const m = l.match(/^(\s*)(.*) \((h=\d+, bf=-?\d+)\)$/); return m ? `${m[1]}<b>${esc(m[2])}</b> <s>${m[3]}</s>` : esc(l); }).join('\n')}</div>
    <div class="metrics"><div>${d.count}<small>nodes</small></div><div>${d.height}<small>height</small></div><div>${d.balance}<small>root balance</small></div></div></div>` : emptyViz('The tree is empty.');
  if (k === 'heap') return d.items.length ? heapSvg(d.items) : emptyViz('The heap is empty.');
  if (k === 'list') return d.items.length ? ringSvg(d) : emptyViz('Nothing is loaded. Play a song to build the ring.');
}
function heapSvg(items) {
  const n = Math.min(items.length, 15), W = 560, pos = i => { const L = Math.floor(Math.log2(i + 1)), idx = i + 1 - 2 ** L; return [(idx + .5) / 2 ** L * W, 28 + L * 66]; };
  let lines = '', nodes = '';
  for (let i = 0; i < n; i++) { const [x, y] = pos(i); if (i) { const [px, py] = pos((i - 1) >> 1); lines += `<line x1="${px}" y1="${py}" x2="${x}" y2="${y}" stroke="var(--faint)" stroke-width="1"/>`; }
    nodes += `<g><title>${esc(items[i].title)}</title><circle cx="${x}" cy="${y}" r="15" fill="${i ? 'var(--panel)' : 'var(--blue)'}" stroke="${i ? 'var(--faint)' : 'var(--blue)'}"/><text x="${x}" y="${y + 4}" text-anchor="middle" font-family="var(--mono)" font-size="12" fill="${i ? 'var(--text)' : 'var(--blue-ink)'}">${items[i].playCount}</text><text x="${x}" y="${y + 29}" text-anchor="middle" font-family="var(--mono)" font-size="9" fill="var(--mute)">${esc(items[i].title.slice(0, 9))}</text></g>`; }
  return `<div style="width:100%"><svg viewBox="0 0 ${W} 250" width="100%">${lines}${nodes}</svg>${items.length > 15 ? `<p class="note">Showing the top 4 levels of ${items.length} songs. Numbers are play counts.</p>` : '<p class="note" style="padding:6px 0 0">Numbers are play counts.</p>'}</div>`;
}
function ringSvg(d) {
  const items = d.items.slice(0, 12), n = items.length, cx = 180, cy = 130, R = 100, rn = 17;
  const pt = (i, r = R) => [cx + r * Math.sin(i / n * 6.2832), cy - r * Math.cos(i / n * 6.2832)];
  let arcs = '', nodes = '';
  if (n > 1) for (let i = 0; i < n; i++) { const j = (i + 1) % n, off = (rn + 5) / R, a1 = i / n * 6.2832 + off, a2 = j / n * 6.2832 - off + (j === 0 ? 6.2832 : 0);
    const p = a => [cx + R * Math.sin(a), cy - R * Math.cos(a)]; const [x1, y1] = p(a1), [x2, y2] = p(a2);
    arcs += `<path d="M${x1} ${y1}A${R} ${R} 0 0 1 ${x2} ${y2}" fill="none" stroke="var(--faint)" stroke-width="1.3" marker-end="url(#ah)"/>`; }
  items.forEach((s, i) => { const [x, y] = pt(i), hot = s.id === d.currentId; nodes += `<g><title>${esc(s.title)}</title><circle cx="${x}" cy="${y}" r="${rn}" fill="${hot ? 'var(--blue)' : 'var(--panel)'}" stroke="${hot ? 'var(--blue)' : 'var(--faint)'}"/><text x="${x}" y="${y + 4}" text-anchor="middle" font-family="var(--mono)" font-size="12" fill="${hot ? 'var(--blue-ink)' : 'var(--text)'}">${i}</text></g>`; });
  const cur = d.items.find(s => s.id === d.currentId);
  return `<div style="text-align:center"><svg viewBox="0 0 360 260" width="360" style="max-width:100%"><defs><marker id="ah" viewBox="0 0 8 8" refX="6" refY="4" markerWidth="7" markerHeight="7" orient="auto"><path d="M0 0L8 4L0 8z" fill="var(--faint)"/></marker></defs>${arcs}${nodes}<text x="${cx}" y="${cy - 2}" text-anchor="middle" font-size="12" fill="var(--mute)">${d.items.length} songs</text><text x="${cx}" y="${cy + 16}" text-anchor="middle" font-size="11" fill="var(--faint)">repeat ${d.repeat ? 'on' : 'off'}</text></svg>
  <p class="note" style="padding:0">${cur ? 'Now at <b style="color:var(--blue-hi)">' + esc(cur.title) + '</b>' : ''}${d.items.length > 12 ? ` (showing the first 12 of ${d.items.length})` : ''}</p></div>`;
}

/* sorting tab */
function sortShell() {
  const m = S.ms, seg = (k, opts) => `<div class="seg">${opts.map(([v, l]) => `<button class="${m[k] === v ? 'on' : ''}" data-act="sort-opt" data-k="${k}" data-v="${v}">${l}</button>`).join('')}</div>`;
  return `<div class="dsa"><div class="stage"><p class="explain">${DSA.sort[1]} ${m.algo === 'merge' ? 'Merge sort splits the list in halves, then merges them back in order.' : 'Quick sort picks a pivot and partitions the list around it.'}</p>
    <div class="sortbar">${seg('algo', [['merge', 'Merge sort'], ['quick', 'Quick sort']])}${seg('field', [['title', 'By title'], ['artist', 'By artist']])}<button class="btn-blue" data-act="sort-run">Run</button></div>
    <div class="canvas" id="sort-viz">${m.run ? sortViz() : emptyViz('Press Run to record the steps.')}</div>
    ${m.run ? `<input type="range" class="scrub" id="scrub" min="0" max="${Math.max(0, m.run.steps.length)}" value="${m.i}" style="--v:${m.i / Math.max(1, m.run.steps.length) * 100}%;width:100%" aria-label="Step">` : ''}</div>
    <div class="steps-box"><h3>${m.run ? `Step ${Math.min(m.i + 1, m.run.steps.length)} of ${m.run.steps.length}` : 'Steps'}</h3><div id="sort-steps">${m.run ? stepsHTML(m.run.steps.slice(0, m.i + 1)) : stepsHTML([])}</div></div>
    <div class="cx">${(m.algo === 'merge' ? [['Time', 'O(n log n)'], ['Extra space', 'O(n)'], ['Stable', 'yes']] : [['Average', 'O(n log n)'], ['Worst case', 'O(n²)'], ['Extra space', 'O(log n)']]).map(([a, b]) => `<dl><dt>${a}</dt><dd>${b}</dd></dl>`).join('')}</div></div>`;
}
function sortViz() {
  const { run, i } = S.ms, done = i >= run.steps.length, step = run.steps[Math.min(i, run.steps.length - 1)] || '';
  let lo = -1, hi = -1, pv = -1;
  if (!done) { const r = [...step.matchAll(/\[(\d+)\.\.(\d+)\]/g)]; if (r.length) { lo = +r[0][1]; hi = +r[r.length - 1][2]; } const f = step.match(/fixed at index (\d+)/); if (f) pv = +f[1]; }
  const list = done ? run.after : run.before;
  return `<ul class="sortlist">${list.map((t, k) => `<li class="${k >= lo && k <= hi ? 'on' : ''} ${k === pv ? 'pivot' : ''}"><span>${k}</span>${esc(t)}</li>`).join('')}</ul>`;
}
function stopSortTimer() { clearInterval(S.ms.timer); S.ms.timer = null; }
function updateSort() {
  const m = S.ms; $('#sort-viz').innerHTML = sortViz();
  $('#sort-steps').innerHTML = stepsHTML(m.run.steps.slice(0, m.i + 1));
  const sc = $('#scrub'); if (sc) { sc.value = m.i; sc.style.setProperty('--v', m.i / Math.max(1, m.run.steps.length) * 100 + '%'); }
  const h = $('.steps-box h3'); if (h) h.textContent = `Step ${Math.min(m.i + 1, m.run.steps.length)} of ${m.run.steps.length}`;
}
async function runSort() {
  stopSortTimer(); const m = S.ms;
  try { m.run = await api(`/dsa/sort?algo=${m.algo}&field=${m.field}`); } catch (e) { return toast(e.message); }
  if (!m.run.steps.length) { m.run = null; return toast('Import at least two songs to see a sort.'); }
  m.i = 0; await render();
  m.timer = setInterval(() => { if (m.i >= m.run.steps.length) return stopSortTimer(); m.i++; updateSort(); }, 450);
}
function afterDsa() { const s = $('.steps'); if (s) s.scrollTop = s.scrollHeight; }

/* ---------- player ---------- */
async function playSong(id, pl) {
  try {
    const r = await api('/player/start', { method: 'POST', body: { songId: id, playlistId: pl || null } });
    await loadSong(r.song);
  } catch (e) { toast(e.message); }
}
async function loadSong(song) {
  S.cur = song; audio.src = `/api/songs/${song.id}/stream`;
  paintPlayer(); refreshLive();
  try { await audio.play(); } catch { }
}
async function step(dir) {
  try {
    const r = await api('/player/' + dir, { method: 'POST' });
    if (!r.song) { if (dir === 'next') { audio.pause(); audio.currentTime = 0; } return toast(dir === 'next' ? 'End of the playlist. Turn on repeat to loop.' : 'You are at the first song.'); }
    await loadSong(r.song);
  } catch (e) { toast(e.message); }
}
function paintPlayer() {
  const s = S.cur;
  $('#p-song').innerHTML = s ? `${cover(s)}<div class="p-meta"><b>${esc(s.title)}</b><span>${esc(s.artist)}</span></div><button class="icon-btn fav ${s.isFavourite ? 'on' : ''}" data-act="fav" data-id="${s.id}" aria-label="Favourite">${ic('heart')}</button>` : '<div class="p-meta"><b style="color:var(--mute)">Nothing playing</b><span>Pick a song to start</span></div>';
  $('#wave-bar').dataset.id = s ? s.id : 0; $('#wave-bar').innerHTML = waveHTML(s ? s.id : 0);
  $('#t-dur').textContent = fmt(s ? s.durationSeconds : 0);
  setProgress(0); paintButtons();
  if ($('#np').classList.contains('open')) paintNP();
}
function paintButtons() {
  const on = !audio.paused && S.cur;
  document.body.classList.toggle('is-playing', !!on);
  $('#b-play').innerHTML = ic(on ? 'pause' : 'play', 'f');
  $('#b-prev').innerHTML = ic('prev'); $('#b-next').innerHTML = ic('next'); $('#b-repeat').innerHTML = ic('repeat');
  $('#b-expand').innerHTML = ic(S.npOpen ? 'down' : 'up'); $('#vol-ic').innerHTML = ic('vol');
  $('#b-repeat').classList.toggle('on', S.repeat);
}
function setProgress(f) {
  $$('#wave-bar .wave-fill, .np-wave .wave-fill').forEach(el => el.style.setProperty('--r', (100 - f * 100) + '%'));
}
audio.addEventListener('timeupdate', () => {
  const d = audio.duration || (S.cur && S.cur.durationSeconds) || 0;
  $('#t-cur').textContent = fmt(audio.currentTime); if (d) setProgress(audio.currentTime / d);
});
audio.addEventListener('loadedmetadata', () => { if (isFinite(audio.duration)) $('#t-dur').textContent = fmt(audio.duration); });
audio.addEventListener('play', paintButtons); audio.addEventListener('pause', paintButtons);
audio.addEventListener('ended', () => step('next'));
audio.addEventListener('error', () => { if (S.cur) toast('This file cannot be played. It may be missing or in an unsupported format.'); });

let seekEl = null;
function seekTo(e) {
  const r = seekEl.getBoundingClientRect(), f = Math.min(1, Math.max(0, (e.clientX - r.left) / r.width));
  if (audio.duration) audio.currentTime = f * audio.duration; setProgress(f);
}
document.addEventListener('pointerdown', e => { const w = e.target.closest('.wave'); if (!w || !S.cur || !(w.id === 'wave-bar' || w.classList.contains('np-wave'))) return; seekEl = w; seekTo(e); });
document.addEventListener('pointermove', e => { if (seekEl) seekTo(e); });
document.addEventListener('pointerup', () => { seekEl = null; });

$('#vol').addEventListener('input', e => { audio.volume = +e.target.value; e.target.style.setProperty('--v', e.target.value * 100 + '%'); try { localStorage.setItem('sf-vol', e.target.value); } catch { } });

/* refresh whatever on screen depends on playback */
function refreshLive() {
  if (['charts', 'dsa'].includes(S.view) && S.dsa !== 'sort') render();
  if (S.view === 'library') $$('.row').forEach(r => r.classList.toggle('cur', S.cur && +r.dataset.id === S.cur.id));
  if (S.npOpen) paintNP();
}

/* ---------- now playing ---------- */
async function paintNP() {
  const s = S.cur, np = $('#np');
  let q = [], h = [];
  try { [q, h] = await Promise.all([api('/queue'), api('/history')]); } catch { }
  np.innerHTML = `<button class="icon-btn np-close" data-act="collapse" aria-label="Close">${ic('down')}</button>
    <div class="np-l">${s ? cover(s) : '<div class="cover" style="aspect-ratio:1;width:100%"></div>'}<div><h1>${esc(s ? s.title : 'Nothing playing')}</h1><p class="sub">${s ? esc(s.artist) + (s.album && s.album !== 'Unknown' ? ' on ' + esc(s.album) : '') : 'Pick a song from your library.'}</p></div></div>
    <div class="np-r"><div class="np-sec-head"><h2>Up next</h2>${q.length ? '<button class="link" data-act="clear-queue">Clear queue</button>' : ''}</div>
      ${q.length ? `<div class="rows">${q.map((x, i) => songRow(x, i)).join('')}</div>` : '<p class="note" style="padding-top:0">Your Play next queue is empty. Songs you queue play before the playlist continues.</p>'}
      <h2>Recently played</h2>${h.length ? `<div class="rows">${h.slice(0, 8).map((x, i) => songRow(x, i)).join('')}</div>` : '<p class="note" style="padding-top:0">Nothing yet.</p>'}</div>
    <div class="wave np-wave" data-id="${s ? s.id : 0}">${waveHTML(s ? s.id : 0, 140)}</div>`;
  const d = audio.duration || (s && s.durationSeconds) || 0; if (d) setProgress(audio.currentTime / d);
}
function openNP() { S.npOpen = true; $('#np').classList.add('open'); paintNP(); paintButtons(); }
function closeNP() { S.npOpen = false; $('#np').classList.remove('open'); paintButtons(); }

/* ---------- menus & dialogs ---------- */
function openMenu(btn, id, pl) {
  const m = $('#menu'), s = [...S.songs].find(x => x.id === id) || S.cur;
  const fav = s && s.isFavourite;
  m.innerHTML = `<button data-act="queue" data-id="${id}">Play next</button><button data-act="fav" data-id="${id}">${fav ? 'Remove from favourites' : 'Add to favourites'}</button><hr>
    <div class="lbl">Add to playlist</div>${S.playlists.map(p => `<button data-act="pl-add" data-id="${id}" data-pl="${p.id}">${esc(p.name)}</button>`).join('')}<button data-act="pl-add" data-id="${id}" data-pl="new">New playlist…</button><hr>
    ${pl ? `<button data-act="pl-remove" data-id="${id}" data-pl="${pl}">Remove from this playlist</button>` : ''}${s && s.mine ? `<button data-act="cover-set" data-id="${id}">Change cover image</button><button class="danger" data-act="song-del" data-id="${id}">Delete from library</button>` : ''}`;
  m.hidden = false;
  const r = btn.getBoundingClientRect(), mh = m.offsetHeight, mw = m.offsetWidth;
  m.style.left = Math.max(8, Math.min(innerWidth - mw - 8, r.right - mw)) + 'px';
  m.style.top = Math.max(8, Math.min(innerHeight - mh - 8, r.bottom + 4)) + 'px';
}
const closeMenu = () => { $('#menu').hidden = true; };
function askName(title, ok) {
  const d = $('#dlg'); $('#dlg-title').textContent = title; $('#dlg-ok').textContent = ok; $('#dlg-input').value = '';
  d.showModal(); $('#dlg-input').focus();
  return new Promise(res => d.addEventListener('close', () => res(d.returnValue === 'ok' ? $('#dlg-input').value.trim() : null), { once: true }));
}
async function newPlaylist() {
  const name = await askName('New playlist', 'Create'); if (!name) return null;
  try { const p = await api('/playlists', { method: 'POST', body: { name } }); await refreshMeta(); toast('Created ' + p.name); return p; } catch (e) { toast(e.message); return null; }
}

/* ---------- import ---------- */
async function importFiles(files) {
  files = [...files]; if (!files.length) return;
  let ok = 0;
  for (const [i, f] of files.entries()) {
    toast(`Importing ${i + 1} of ${files.length}…`);
    const fd = new FormData(); fd.append('file', f);
    try { await api('/songs/import', { method: 'POST', body: fd }); ok++; } catch (e) { toast(e.message); await new Promise(r => setTimeout(r, 1800)); }
  }
  if (ok) toast(`Imported ${ok} ${ok === 1 ? 'song' : 'songs'}`);
  await refreshMeta(); render();
}
['dragover', 'dragenter'].forEach(t => document.addEventListener(t, e => { if (e.dataTransfer?.types?.includes('Files')) { e.preventDefault(); $('#drop')?.classList.add('drag'); } }));
document.addEventListener('dragleave', () => $('#drop')?.classList.remove('drag'));
document.addEventListener('drop', e => { if (e.dataTransfer?.files?.length) { e.preventDefault(); $('#drop')?.classList.remove('drag'); importFiles(e.dataTransfer.files); } });
$('#file').addEventListener('change', e => { importFiles(e.target.files); e.target.value = ''; });

/* ---------- events ---------- */
document.addEventListener('click', async e => {
  const el = e.target.closest('[data-act]');
  if (!e.target.closest('#menu') && !(el && el.dataset.act === 'menu')) closeMenu();
  if (!el) return;
  if (el.closest('#menu')) closeMenu();
  const a = el.dataset.act, id = +el.dataset.id, pl = el.dataset.pl;
  try {
    switch (a) {
      case 'nav': return go(el.dataset.view);
      case 'play': return playSong(id, pl ? +pl : null);
      case 'toggle': if (!S.cur) { if (S.songs.length) return playSong(S.songs[0].id); return toast('Import a song first.'); } return audio.paused ? audio.play() : audio.pause();
      case 'next': return step('next');
      case 'prev': return step('previous');
      case 'repeat': { const r = await api('/player/repeat', { method: 'POST', body: { on: !S.repeat } }); S.repeat = r.repeat; paintButtons(); return toast(S.repeat ? 'Repeat is on' : 'Repeat is off'); }
      case 'expand': return S.npOpen ? closeNP() : openNP();
      case 'collapse': return closeNP();
      case 'import': return $('#file').click();
      case 'logout': return logout();
      case 'cover-set': closeMenu(); S.coverFor = id; return $('#coverfile').click();
      case 'fav': { const r = await api('/songs/' + id + '/favourite', { method: 'POST' }); S.songs.forEach(s => { if (s.id === id) s.isFavourite = r.isFavourite; }); if (S.cur && S.cur.id === id) { S.cur.isFavourite = r.isFavourite; paintPlayer(); } $$(`.fav[data-id="${id}"]`).forEach(b => b.classList.toggle('on', r.isFavourite)); return; }
      case 'menu': e.stopPropagation(); return openMenu(el, id, pl ? +pl : null);
      case 'queue': closeMenu(); await api('/queue/' + id, { method: 'POST' }); toast('Added to Play next'); return S.npOpen && paintNP();
      case 'clear-queue': await api('/queue', { method: 'DELETE' }); return paintNP();
      case 'song-del': closeMenu(); if (!confirm('Delete this song and its audio file from your library?')) return; await api('/songs/' + id, { method: 'DELETE' }); if (S.cur && S.cur.id === id) { audio.pause(); audio.removeAttribute('src'); S.cur = null; paintPlayer(); } toast('Song deleted'); await refreshMeta(); return render();
      case 'pl-new': { const p = await newPlaylist(); if (p) go('playlists', p.id); return; }
      case 'pl-open': return go('playlists', id);
      case 'pl-del': if (!confirm('Delete this playlist? Your songs stay in the library.')) return; await api('/playlists/' + id, { method: 'DELETE' }); await refreshMeta(); return go('playlists');
      case 'pl-add': { closeMenu(); let pid = pl; if (pl === 'new') { const p = await newPlaylist(); if (!p) return; pid = p.id; } await api(`/playlists/${pid}/songs/${id}`, { method: 'POST' }); await refreshMeta(); return toast('Added to playlist'); }
      case 'pl-remove': closeMenu(); await api(`/playlists/${pl}/songs/${id}`, { method: 'DELETE' }); await refreshMeta(); return render();
      case 'dsa-tab': stopSortTimer(); S.dsa = el.dataset.id; return render();
      case 'sort-opt': S.ms[el.dataset.k] = el.dataset.v; stopSortTimer(); S.ms.run = null; return render();
      case 'sort-run': return runSort();
    }
  } catch (err) { toast(err.message); }
});
document.addEventListener('input', e => {
  if (e.target.id === 'q') { clearTimeout(S.qt); S.qt = setTimeout(() => { S.q = e.target.value; loadRows(); }, 160); }
  if (e.target.id === 'scrub') { stopSortTimer(); S.ms.i = +e.target.value; updateSort(); }
});
document.addEventListener('change', e => { if (e.target.id === 'sort') { S.sort = e.target.value; loadRows(); } });
document.addEventListener('keydown', e => {
  if (e.key === 'Escape') { closeMenu(); closeNP(); }
  if (e.code === 'Space' && !/INPUT|SELECT|TEXTAREA|BUTTON/.test(e.target.tagName)) { e.preventDefault(); $('#b-play').click(); }
});
$('#dlg-cancel').addEventListener('click', () => $('#dlg').close('cancel'));
$('#dlg-form').addEventListener('submit', e => { if (!$('#dlg-input').value.trim()) { e.preventDefault(); $('#dlg-input').focus(); } });

/* ---------- cover upload ---------- */
$('#coverfile').addEventListener('change', async e => {
  const f = e.target.files[0]; e.target.value = ''; if (!f || !S.coverFor) return;
  const id = S.coverFor, fd = new FormData(); fd.append('file', f);
  try {
    await api(`/songs/${id}/cover`, { method: 'POST', body: fd });
    coverVer[id] = Date.now(); toast('Cover updated');
    await refreshMeta(); if (S.cur && S.cur.id === id) { S.cur.hasCover = true; paintPlayer(); }
    render();
  } catch (err) { toast(err.message); }
});

/* ---------- accounts ---------- */
const A = { mode: 'login' };
function setAuthMode(m) {
  A.mode = m;
  $$('#auth-seg button').forEach(b => b.classList.toggle('on', b.dataset.mode === m));
  $('#au-go').textContent = m === 'login' ? 'Log in' : 'Create account';
  $('#auth-sub').textContent = m === 'login' ? 'Welcome back. Your music is waiting.' : 'Make an account to keep your own playlists and favourites.';
  $('#au-pass').autocomplete = m === 'login' ? 'current-password' : 'new-password';
  $('#auth-err').textContent = '';
}
function showAuth() {
  stopSortTimer(); audio.pause(); closeNP();
  $('#auth-wave').innerHTML = waveHTML(11, 64);
  $('#au-pass').value = ''; $('#auth').hidden = false; $('#au-user').focus();
}
const hideAuth = () => { $('#auth').hidden = true; };
$('#auth-seg').addEventListener('click', e => { const b = e.target.closest('button[data-mode]'); if (b) setAuthMode(b.dataset.mode); });
$('#auth-form').addEventListener('submit', async e => {
  e.preventDefault(); const go = $('#au-go'); go.disabled = true;
  try {
    S.user = await api('/auth/' + A.mode, { method: 'POST', body: { username: $('#au-user').value.trim(), password: $('#au-pass').value } });
    hideAuth(); $('#au-pass').value = ''; await start();
  } catch (err) { $('#auth-err').textContent = err.message; }
  go.disabled = false;
});
async function logout() {
  try { await api('/auth/logout', { method: 'POST' }); } catch { }
  audio.pause(); audio.removeAttribute('src');
  Object.assign(S, { user: null, cur: null, songs: [], playlists: [], total: 0, q: '', plId: null, repeat: false });
  paintShell(); paintPlayer(); $('#main').innerHTML = ''; setAuthMode('login'); showAuth();
}

/* ---------- boot ---------- */
async function start() {
  S.view = 'home'; S.plId = null; paintShell(); paintPlayer();
  try { await refreshMeta(); } catch (e) { $('#main').innerHTML = `<div class="empty"><h2>Can't reach the server</h2><p>${esc(e.message)}</p></div>`; return; }
  render();
}
(async function boot() {
  let v = 0.8; try { v = +(localStorage.getItem('sf-vol') ?? 0.8); } catch { }
  audio.volume = v; $('#vol').value = v; $('#vol').style.setProperty('--v', v * 100 + '%');
  paintShell(); paintPlayer();
  try { S.user = await api('/auth/me'); }
  catch (e) {
    if (e.status === 401) return showAuth();
    $('#main').innerHTML = `<div class="empty"><h2>Can't reach the server</h2><p>${esc(e.message)}</p></div>`; return;
  }
  start();
})();
