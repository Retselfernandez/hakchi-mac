import pathlib

p = pathlib.Path.home() / "Developer/hakchi-mac/ui/build_app.py"
s = p.read_text()

LIB_CSS = r'''
  /* --- navegación y biblioteca --- */
  .nav{display:flex;align-items:center;gap:4px;margin-bottom:-6px}
  .nav button{appearance:none;border:0;background:none;font:inherit;cursor:pointer;color:var(--muted);font-size:12px;font-weight:600;padding:6px 10px;border-radius:7px}
  .nav button:hover{color:var(--text);background:rgba(255,255,255,.04)}
  .nav button.on{color:var(--text);background:rgba(255,255,255,.08)}
  .navright{margin-left:auto;font-size:11px;color:var(--dim)}
  .view{display:flex;flex-direction:column;gap:16px;flex:1;min-height:0}

  .credit{margin-top:10px;font-size:10.5px;color:var(--dim);letter-spacing:.2px}
  .credit .who{color:var(--muted);font-weight:600}

  .libstats{display:grid;grid-template-columns:104px 128px 1fr;gap:12px}
  .stat{background:var(--panel);border:1px solid var(--line);border-radius:12px;padding:11px 14px;display:flex;flex-direction:column;gap:1px}
  .stat b{font-size:19px;font-weight:650;letter-spacing:-.4px;font-variant-numeric:tabular-nums}
  .stat span{font-size:10.5px;color:var(--dim)}
  .stat.wide{gap:5px;justify-content:center}
  .cap{display:flex;align-items:center;gap:10px}
  .capbar{flex:1;height:5px;border-radius:99px;background:rgba(255,255,255,.07);overflow:hidden}
  .capbar i{display:block;height:100%;width:0;background:linear-gradient(90deg,var(--red2),var(--red));border-radius:99px;transition:width .25s}
  .cap span{font-size:10.5px;color:var(--muted);font-variant-numeric:tabular-nums;white-space:nowrap}
  .caplabel{font-size:10px;color:var(--dim)}

  .libtoolbar{display:flex;align-items:center;gap:10px}
  .search{flex:1;background:rgba(255,255,255,.04);border:1px solid var(--line);border-radius:9px;color:var(--text);font:inherit;font-size:12px;padding:8px 11px;outline:none}
  .search:focus{border-color:rgba(240,86,92,.45)}
  .seg{display:flex;gap:2px;background:rgba(255,255,255,.04);border:1px solid var(--line);border-radius:8px;padding:3px}
  .seg button{appearance:none;border:0;background:none;font:inherit;font-size:11px;color:var(--muted);cursor:pointer;padding:4px 9px;border-radius:6px}
  .seg button.on{background:rgba(255,255,255,.1);color:var(--text)}
  .check{display:flex;align-items:center;gap:6px;font-size:11.5px;color:var(--muted);white-space:nowrap}
  .check input{accent-color:var(--red)}

  .liblist{flex:1;min-height:0;overflow:auto;border:1px solid var(--line);border-radius:14px;background:rgba(0,0,0,.22)}
  .row{display:grid;grid-template-columns:22px 38px 1fr 150px 74px;gap:12px;align-items:center;padding:7px 14px;border-bottom:1px solid rgba(255,255,255,.045);cursor:pointer}
  .row:last-child{border-bottom:0}
  .row:hover{background:rgba(255,255,255,.03)}
  .row.sel{background:rgba(240,86,92,.07)}
  .row.bad{opacity:.45}
  .row input{accent-color:var(--red);cursor:pointer}
  .cover{width:32px;height:32px;border-radius:7px;display:flex;align-items:center;justify-content:center;font-size:8px;font-weight:700;letter-spacing:.4px;color:#111}
  .cover.nes{background:linear-gradient(135deg,#EFEFF1,#B9BBC0)}
  .cover.snes{background:linear-gradient(135deg,#D5C7F5,#8E7BC0);color:#1A1526}
  .gtitle{font-size:12.5px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
  .tags{margin-left:7px;font-size:10px;color:var(--amber)}
  .gmeta{font-size:10.5px;color:var(--muted)}
  .gsize{font-size:10.5px;color:var(--dim);text-align:right;font-variant-numeric:tabular-nums}

  .empty{height:100%;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:10px;padding:30px;text-align:center}
  .emptytitle{font-size:15px;font-weight:600}
  .emptytext{font-size:12px;color:var(--muted);max-width:440px;line-height:1.55}
  .libfoot{display:flex;align-items:center;gap:16px}
  .libfoot .note{font-size:11px;color:var(--dim);flex:1}

  .toast{position:fixed;left:50%;bottom:26px;transform:translateX(-50%);background:rgba(30,32,38,.96);border:1px solid var(--line);color:var(--text);font-size:12px;padding:9px 14px;border-radius:9px;box-shadow:0 10px 30px rgba(0,0,0,.5);z-index:100;animation:toastin .18s ease}
  @keyframes toastin{from{opacity:0;transform:translate(-50%,6px)}to{opacity:1;transform:translate(-50%,0)}}
'''

LIB_MARKUP = r'''
      <section class="view" id="view-library" hidden>
        <div class="head">
          <div>
            <h1>Biblioteca</h1>
            <div class="sub" id="libPath">~/Documents/hakchi/roms</div>
          </div>
          <div class="actions">
            <button class="btn ghost" id="libOpen">Abrir carpeta</button>
            <button class="btn ghost" id="libScan">Escanear</button>
          </div>
        </div>

        <div class="libstats">
          <div class="stat"><b id="libTotal">0</b><span>juegos</span></div>
          <div class="stat"><b id="libSel">0</b><span>seleccionados</span></div>
          <div class="stat wide">
            <div class="cap"><div class="capbar"><i id="capFill"></i></div><span id="capText">0 KB / 354,0 MB</span></div>
            <span class="caplabel">espacio disponible en la consola</span>
          </div>
        </div>

        <div class="libtoolbar">
          <input id="libSearch" class="search" placeholder="Buscar por título o archivo…" autocomplete="off">
          <div class="seg" id="libFilter">
            <button data-p="all" class="on">Todos</button>
            <button data-p="NES">NES</button>
            <button data-p="SNES">SNES</button>
          </div>
          <label class="check"><input type="checkbox" id="libCompat"> Solo compatibles</label>
        </div>

        <div class="liblist" id="libList"></div>

        <div class="libfoot">
          <span class="note">Solo ROMs volcadas de cartuchos que poseas.</span>
          <div class="actions">
            <button class="btn ghost" id="libClear">Quitar todo</button>
            <button class="btn primary" id="libSave">Guardar selección</button>
          </div>
        </div>
      </section>
'''

LIB_JS = r'''
  // ---- biblioteca ----
  const lib = { games: [], selected: new Set(), capacity: 0, reserved: 0, loaded: false, q: '', platform: 'all', compat: false };

  function fmtSize(bytes) {
    if (bytes >= 1048576) return (bytes / 1048576).toFixed(1).replace('.', ',') + ' MB';
    return Math.round(bytes / 1024) + ' KB';
  }

  function toast(message) {
    const el = document.createElement('div');
    el.className = 'toast';
    el.textContent = message;
    document.body.appendChild(el);
    setTimeout(() => el.remove(), 2400);
  }

  async function loadLibrary(notify) {
    try {
      const response = await fetch('/api/library');
      const data = await response.json();
      lib.games = data.games || [];
      lib.selected = new Set(data.selected || []);
      lib.capacity = data.capacityBytes || 0;
      lib.reserved = data.reservedBytes || 0;
      lib.loaded = true;
      if (data.folders && data.folders.root) $('#libPath').textContent = data.folders.root;
      renderLibrary();
      if (notify) toast('Biblioteca actualizada: ' + lib.games.length + ' juegos');
    } catch (err) {
      console.error(err);
      toast('No se pudo leer la biblioteca');
    }
  }

  function filteredGames() {
    const q = lib.q.trim().toLowerCase();
    return lib.games.filter(g => {
      if (lib.platform !== 'all' && g.platform !== lib.platform) return false;
      if (lib.compat && !g.compatible) return false;
      if (q && !g.title.toLowerCase().includes(q) && !g.file.toLowerCase().includes(q)) return false;
      return true;
    });
  }

  function renderLibrary() {
    const list = $('#libList');
    const games = filteredGames();
    list.innerHTML = '';

    if (!lib.games.length) {
      const empty = document.createElement('div');
      empty.className = 'empty';
      empty.innerHTML = '<div class="emptytitle">No hay ROMs todavía</div>' +
        '<div class="emptytext">Copia tus archivos <b>.nes</b>, <b>.fds</b>, <b>.sfc</b> o <b>.smc</b> en la carpeta de la biblioteca y pulsa Escanear.</div>' +
        '<button class="btn ghost" id="emptyOpen">Abrir carpeta</button>';
      list.appendChild(empty);
      const open = empty.querySelector('#emptyOpen');
      if (open) open.addEventListener('click', openRoms);
    } else if (!games.length) {
      const empty = document.createElement('div');
      empty.className = 'empty';
      empty.innerHTML = '<div class="emptytext">Ningún juego coincide con el filtro.</div>';
      list.appendChild(empty);
    } else {
      for (const game of games) list.appendChild(rowFor(game));
    }

    updateStats();
  }

  function rowFor(game) {
    const row = document.createElement('div');
    row.className = 'row' + (lib.selected.has(game.id) ? ' sel' : '') + (game.compatible ? '' : ' bad');

    const cb = document.createElement('input');
    cb.type = 'checkbox';
    cb.checked = lib.selected.has(game.id);
    cb.disabled = !game.compatible;
    cb.addEventListener('click', e => e.stopPropagation());
    cb.addEventListener('change', () => toggle(game.id, cb.checked, row));

    const cover = document.createElement('div');
    cover.className = 'cover ' + game.platform.toLowerCase();
    cover.textContent = game.platform;

    const title = document.createElement('div');
    title.className = 'gtitle';
    title.textContent = game.title;
    if (game.note) {
      const tag = document.createElement('span');
      tag.className = 'tags';
      tag.textContent = game.note;
      title.appendChild(tag);
    }

    const meta = document.createElement('div');
    meta.className = 'gmeta';
    meta.textContent = (game.mapper !== null && game.mapper !== undefined ? 'mapper ' + game.mapper + ' · ' : '') + game.region;

    const size = document.createElement('div');
    size.className = 'gsize';
    size.textContent = fmtSize(game.size);

    row.append(cb, cover, title, meta, size);
    row.addEventListener('click', () => {
      if (game.compatible) toggle(game.id, !lib.selected.has(game.id), row);
    });

    return row;
  }

  function toggle(id, on, row) {
    if (on) lib.selected.add(id); else lib.selected.delete(id);
    if (row) {
      row.classList.toggle('sel', on);
      const cb = row.querySelector('input');
      if (cb) cb.checked = on;
    }
    updateStats();
    queueSave();
  }

  function updateStats() {
    const selected = lib.games.filter(g => lib.selected.has(g.id));
    const used = selected.reduce((sum, g) => sum + g.size, 0);
    const usable = Math.max(1, lib.capacity - lib.reserved);

    $('#libTotal').textContent = lib.games.length;
    $('#libSel').textContent = selected.length;
    $('#navSel').textContent = selected.length
      ? selected.length + (selected.length === 1 ? ' juego seleccionado' : ' juegos seleccionados')
      : '';

    const fill = $('#capFill');
    fill.style.width = Math.min(100, used * 100 / usable) + '%';
    fill.style.background = used > usable ? 'var(--red)' : '';
    $('#capText').textContent = fmtSize(used) + ' / ' + fmtSize(usable);
  }

  let saveTimer = null;

  function queueSave() {
    clearTimeout(saveTimer);
    saveTimer = setTimeout(saveSelection, 400);
  }

  function saveSelection() {
    fetch('/api/library/select', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ ids: [...lib.selected] })
    }).catch(err => console.error(err));
  }

  function openRoms() {
    fetch('/api/library/open', { method: 'POST' }).catch(err => console.error(err));
  }

  function showView(view) {
    document.querySelectorAll('.nav button').forEach(b => b.classList.toggle('on', b.dataset.view === view));
    $('#view-install').hidden = view !== 'install';
    $('#view-library').hidden = view !== 'library';
    if (view === 'library' && !lib.loaded) loadLibrary();
  }

  document.querySelectorAll('.nav button').forEach(b => {
    b.addEventListener('click', () => showView(b.dataset.view));
  });

  $('#libOpen').addEventListener('click', openRoms);
  $('#libScan').addEventListener('click', () => loadLibrary(true));
  $('#libClear').addEventListener('click', () => {
    lib.selected.clear();
    renderLibrary();
    queueSave();
  });
  $('#libSave').addEventListener('click', () => {
    clearTimeout(saveTimer);
    saveSelection();
    toast('Selección guardada · ' + lib.selected.size + ' juegos');
  });
  $('#libSearch').addEventListener('input', e => {
    lib.q = e.target.value;
    renderLibrary();
  });
  $('#libCompat').addEventListener('change', e => {
    lib.compat = e.target.checked;
    renderLibrary();
  });
  document.querySelectorAll('#libFilter button').forEach(b => {
    b.addEventListener('click', () => {
      lib.platform = b.dataset.p;
      document.querySelectorAll('#libFilter button').forEach(x => x.classList.toggle('on', x === b));
      renderLibrary();
    });
  });

  if (new URLSearchParams(location.search).get('view') === 'library') showView('library');
'''

# 1. CSS
anchor = '  .placeholder{color:#5F6672}\n"""'
assert anchor in s
s = s.replace(anchor, '  .placeholder{color:#5F6672}\n' + LIB_CSS + '\n"""')

# 2. credit
anchor = '''      <div class="meta">
        <span>CLV-001 · Allwinner R16</span>
        <span id="metaRight">—</span>
      </div>'''
assert anchor in s
s = s.replace(anchor, anchor + '''
      <div class="credit">desarrollado por <span class="who">@Retsel</span></div>''')

# 3. nav + install view
anchor = '    <main class="main">'
assert anchor in s
s = s.replace(anchor, '''    <main class="main">
      <div class="nav">
        <button data-view="install" class="on">Instalación</button>
        <button data-view="library">Biblioteca</button>
        <span class="navright" id="navSel"></span>
      </div>
      <section class="view" id="view-install">''')

# 4. close install view + library view
anchor = '''      </div>
    </main>'''
assert s.count(anchor) == 1
s = s.replace(anchor, '''      </div>
      </section>
''' + LIB_MARKUP + '''    </main>''')

# 5. JS
anchor = '''  $('#btnLog').addEventListener('click', () => logEl.scrollIntoView({ behavior: 'smooth' }));
})();'''
assert anchor in s
s = s.replace(anchor, '''  $('#btnLog').addEventListener('click', () => logEl.scrollIntoView({ behavior: 'smooth' }));
''' + LIB_JS + '''})();''')

p.write_text(s)
print('build_app.py patched')
