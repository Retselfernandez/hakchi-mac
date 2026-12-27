import re, pathlib

root = pathlib.Path.home() / "Developer/hakchi-mac/ui"
mock = (root / "mockup.html").read_text()
style = re.search(r"<style>(.*?)</style>", mock, re.S).group(1)

extra = """
  /* --- app overrides --- */
  #chips:empty{display:none}
  body[data-state="working"] .status{background:rgba(242,180,75,.10);border-color:rgba(242,180,75,.35);color:#F6C36B}
  body[data-state="working"] .status .pulse{background:var(--amber);animation:pulse 1.8s infinite}
  body[data-state="working"] .status.connected{background:rgba(63,214,140,.10);border-color:rgba(63,214,140,.4);color:#6EE7AE}
  body[data-state="working"] .status.connected .pulse{background:var(--green);box-shadow:0 0 10px rgba(63,214,140,.8);animation:none}
  .step.pending .n{opacity:.85}
  .log pre .line{display:block}
  .log pre .msg{white-space:pre-wrap;word-break:break-word}
  [hidden]{display:none !important}
  body.app{background:var(--bg2);display:block}
  body.app .window{width:100vw;height:100vh;border:0;border-radius:0;box-shadow:none}
  body.app .titlebar{display:none}
  .placeholder{color:#5F6672}

  /* --- navegación y biblioteca --- */
  .nav{display:flex;align-items:center;gap:4px;margin-bottom:-6px}
  .nav button{appearance:none;border:0;background:none;font:inherit;cursor:pointer;color:var(--muted);font-size:12px;font-weight:600;padding:6px 10px;border-radius:7px}
  .nav button:hover{color:var(--text);background:rgba(255,255,255,.04)}
  .nav button.on{color:var(--text);background:rgba(255,255,255,.08)}
  .navright{margin-left:auto;font-size:11px;color:var(--dim)}
  .view{display:flex;flex-direction:column;gap:16px;flex:1;min-height:0}

  .credit{margin-top:12px;font-size:10.5px;color:var(--dim);letter-spacing:.2px;display:flex;align-items:center;gap:10px}
  .creditlogo{width:38px;height:38px;border-radius:9px;image-rendering:pixelated;box-shadow:0 6px 16px rgba(0,0,0,.4)}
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

  .liblist{flex:1;min-height:0;overflow:auto;position:relative;border:1px solid var(--line);border-radius:14px;background:rgba(0,0,0,.22)}
  .row{display:grid;grid-template-columns:22px 38px 1fr 150px 74px;gap:12px;align-items:center;padding:7px 14px;border-bottom:1px solid rgba(255,255,255,.045);cursor:pointer}
  .row:last-child{border-bottom:0}
  .row:hover{background:rgba(255,255,255,.03)}
  .row.sel{background:rgba(255,255,255,.03);box-shadow:inset 2px 0 0 rgba(240,86,92,.45)}
  .row.bad{opacity:.45}
  .row input{accent-color:var(--red);cursor:pointer}
  .cover{width:32px;height:32px;border-radius:7px;display:flex;align-items:center;justify-content:center;font-size:8px;font-weight:700;letter-spacing:.4px;color:#111}
  .cover.nes{background:linear-gradient(135deg,#EFEFF1,#B9BBC0)}
  .cover.snes{background:linear-gradient(135deg,#D5C7F5,#8E7BC0);color:#1A1526}
  .gtitle{font-size:12.5px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
  .tags{margin-left:7px;font-size:10px;color:var(--amber)}
  .gmeta{font-size:10.5px;color:var(--muted)}
  .gsize{font-size:10.5px;color:var(--dim);text-align:right;font-variant-numeric:tabular-nums}

  .emptylogo{width:92px;height:92px;border-radius:18px;image-rendering:pixelated;box-shadow:0 14px 34px rgba(0,0,0,.45);margin-bottom:2px}
  .empty{position:absolute;inset:0;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:10px;padding:30px;text-align:center}
  .emptytitle{font-size:15px;font-weight:600}
  .emptytext{font-size:12px;color:var(--muted);max-width:440px;line-height:1.55}
  .libfoot{display:flex;align-items:center;gap:16px}
  .libfoot .note{font-size:11px;color:var(--dim);flex:1}

  body[data-view="library"] .devicewrap,
  body[data-view="library"] #pill,
  body[data-view="library"] #hint{display:none}


  .devicewrap{height:184px}
  .devicens-wrap{position:relative;width:96%;max-width:320px;z-index:1}
  .devicens{width:100%;height:auto;display:block;filter:drop-shadow(0 16px 18px rgba(0,0,0,.55))}
  .led{position:absolute;left:14.03%;top:72.5%;width:1.7%;aspect-ratio:1;transform:translate(-50%,-50%);
    border-radius:50%;background:#E04545;box-shadow:0 0 5px rgba(224,69,69,.9),0 0 12px rgba(224,69,69,.45);
    transition:background .25s,box-shadow .25s;animation:ledpulse 2s infinite}
  .led::after{content:"";position:absolute;inset:-150%;border-radius:50%;
    background:radial-gradient(circle,rgba(224,69,69,.35),transparent 65%);transition:.25s}
  body.device-on .led{background:#43E39A;box-shadow:0 0 7px rgba(67,227,154,.95),0 0 18px rgba(67,227,154,.5);animation:none}
  body.device-on .led::after{background:radial-gradient(circle,rgba(67,227,154,.45),transparent 65%)}
  body.device-on .devicewrap{border-color:rgba(63,214,140,.28);
    background:radial-gradient(260px 140px at 50% 55%, rgba(63,214,140,.10), transparent 70%), rgba(255,255,255,.02)}
  @keyframes ledpulse{0%,100%{opacity:.72}50%{opacity:1}}
  .devicewrap::after{content:"";position:absolute;left:14%;right:14%;bottom:26px;height:12px;background:radial-gradient(ellipse,rgba(0,0,0,.55),transparent 70%);filter:blur(5px);z-index:0}
  .actions{display:flex;align-items:center;gap:10px}
  .liblist.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(128px,1fr));gap:12px;padding:14px;align-content:start}
  .tile{display:flex;flex-direction:column;gap:7px;cursor:pointer;min-width:0}
  .tile .art{position:relative;aspect-ratio:3/4;border-radius:10px;overflow:hidden;border:1px solid var(--line);background:linear-gradient(160deg,#1A1C22,#101116);transition:transform .15s,border-color .15s,box-shadow .15s}
  .tile:hover .art{border-color:rgba(255,255,255,.22);transform:translateY(-2px)}
  .tile.sel .art{border-color:rgba(240,86,92,.65);box-shadow:0 0 0 2px rgba(240,86,92,.22)}
  .tile.bad{opacity:.4;cursor:default}
  .tile .art img{width:100%;height:100%;object-fit:cover;display:block;image-rendering:pixelated}
  .tile .art.shot img{object-fit:contain;padding:16px 10px 42px}
  .tile .art.shot{background:linear-gradient(160deg,#262933,#14151A)}
  .tile .fallback{position:absolute;inset:0;display:flex;align-items:center;justify-content:center;font-size:26px;font-weight:700;letter-spacing:1px;color:rgba(255,255,255,.72)}
  .tile .fbtitle{font-size:11.5px;font-weight:600;line-height:1.3;letter-spacing:0;text-align:center;color:rgba(255,255,255,.88);padding:0 10px;display:-webkit-box;-webkit-line-clamp:4;-webkit-box-orient:vertical;overflow:hidden}
  .tile .art.noart .name{display:none}
  .tile .fallback.nes{background:linear-gradient(160deg,#4A4C55,#23252B)}
  .tile .fallback.snes{background:linear-gradient(160deg,#4B3E66,#241D33)}
  .tile .name{position:absolute;left:0;right:0;bottom:0;padding:24px 10px 9px;font-size:11px;font-weight:600;line-height:1.25;background:linear-gradient(transparent,rgba(6,7,9,.94));display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden}
  .tile .badge{position:absolute;top:7px;left:7px;font-size:8.5px;font-weight:700;letter-spacing:.6px;padding:3px 6px;border-radius:5px;background:rgba(0,0,0,.55);color:#D7DAE0;backdrop-filter:blur(4px)}
  .tile .check{position:absolute;top:7px;right:7px;width:20px;height:20px;border-radius:50%;border:1.5px solid rgba(255,255,255,.35);background:rgba(0,0,0,.45);display:flex;align-items:center;justify-content:center;font-size:11px;color:transparent}
  .tile.sel .check{background:var(--red);border-color:var(--red);color:#fff}
  .tile .meta{font-size:10px;color:var(--dim);display:flex;justify-content:space-between;gap:6px;padding:0 2px}
  .tile .meta .warn{color:var(--amber)}
  .more{grid-column:1/-1;justify-self:center;margin:8px 0 12px;color:var(--muted);border:1px solid var(--line);background:rgba(255,255,255,.03)}
  .liblist:not(.grid) .more{display:block;width:100%;margin:10px 0}

  body .status.connected{border-color:rgba(63,214,140,.4);background:rgba(63,214,140,.10);color:#6EE7AE}
  body .status.connected .pulse{background:var(--green);box-shadow:0 0 10px rgba(63,214,140,.8);animation:none}
  .modal{position:fixed;inset:0;background:rgba(0,0,0,.62);backdrop-filter:blur(6px);display:flex;align-items:center;justify-content:center;z-index:200}
  .modalcard{width:420px;background:linear-gradient(180deg,#16181E,#0E1014);border:1px solid var(--line);border-radius:16px;padding:22px;box-shadow:0 30px 80px rgba(0,0,0,.6)}
  .modalcard h3{font-size:16px;margin-bottom:8px}
  .modalcard p{font-size:12.5px;color:var(--muted);line-height:1.55;margin-bottom:18px}
  .modalcard .actions{display:flex;justify-content:flex-end;gap:10px}
  .toast{position:fixed;left:50%;bottom:26px;transform:translateX(-50%);background:rgba(30,32,38,.96);border:1px solid var(--line);color:var(--text);font-size:12px;padding:9px 14px;border-radius:9px;box-shadow:0 10px 30px rgba(0,0,0,.5);z-index:100;animation:toastin .18s ease}
  @keyframes toastin{from{opacity:0;transform:translate(-50%,6px)}to{opacity:1;transform:translate(-50%,0)}}

"""

device_svg = """
        <svg viewBox="0 0 240 150" aria-hidden="true">
          <defs>
            <linearGradient id="body" x1="0" y1="0" x2="0" y2="1">
              <stop offset="0" stop-color="#F1F1F3"/><stop offset=".55" stop-color="#D3D4D8"/><stop offset="1" stop-color="#B2B4BA"/>
            </linearGradient>
            <linearGradient id="band" x1="0" y1="0" x2="0" y2="1">
              <stop offset="0" stop-color="#56585F"/><stop offset="1" stop-color="#2B2D33"/>
            </linearGradient>
            <linearGradient id="slot" x1="0" y1="0" x2="0" y2="1">
              <stop offset="0" stop-color="#0F1013"/><stop offset="1" stop-color="#272930"/>
            </linearGradient>
          </defs>
          <ellipse cx="118" cy="139" rx="88" ry="8" fill="rgba(0,0,0,.42)"/>
          <rect x="23" y="25" width="196" height="108" rx="10" fill="rgba(0,0,0,.35)"/>
          <rect x="20" y="22" width="196" height="108" rx="10" fill="url(#body)"/>
          <path d="M20 32a10 10 0 0 1 10-10h176a10 10 0 0 1 10 10v17H20z" fill="url(#band)"/>
          <rect x="20" y="48.5" width="196" height="1.5" fill="rgba(0,0,0,.35)"/>
          <rect x="58" y="56" width="120" height="12" rx="4" fill="url(#slot)"/>
          <rect x="63" y="58.5" width="110" height="2" rx="1" fill="rgba(255,255,255,.13)"/>
          <rect x="52" y="76" width="132" height="44" rx="6" fill="rgba(255,255,255,.10)" stroke="rgba(0,0,0,.14)"/>
          <rect x="60" y="84" width="116" height="4" rx="2" fill="rgba(0,0,0,.10)"/>
          <rect x="60" y="96" width="30" height="12" rx="3" fill="#2B2D33"/>
          <text x="75" y="105" text-anchor="middle" font-family="-apple-system" font-size="6" letter-spacing=".7" fill="#C9CBD1">NES</text>
          <rect x="185" y="29" width="14" height="8" rx="4" fill="#D84046"/>
          <circle cx="192" cy="33" r="2" fill="rgba(255,255,255,.45)"/>
          <g fill="#2B2D33">
            <rect x="36" y="96" width="18" height="14" rx="3"/>
            <rect x="186" y="96" width="18" height="14" rx="3"/>
          </g>
          <g fill="#17181C">
            <rect x="40" y="100" width="10" height="6" rx="2"/>
            <rect x="190" y="100" width="10" height="6" rx="2"/>
          </g>
        </svg>
"""

device_svg = '<div class="devicens-wrap"><img class="devicens" src="/nes-front.png" alt="NES Classic"><span class="led"></span></div>'

html = """<!doctype html>
<html lang="es">
<head>
<meta charset="utf-8">
<title>hakchi — Instalación</title>
<link rel="icon" href="/logo.png">
<style>__STYLE__</style>
<style>__EXTRA__</style>
</head>
<body data-state="waiting">
<div class="window">

  <div class="titlebar">
    <div class="traffic"><i class="dot r"></i><i class="dot y"></i><i class="dot g"></i></div>
    <div class="title">hakchi — Instalación</div>
    <div class="badge" id="mode" style="margin-left:auto">demo</div>
  </div>

  <div class="body">
    <aside class="rail">
      <div class="brand">
        <div class="name">hakchi<span>.</span></div>
        <div class="os">macOS</div>
      </div>

      <div class="devicewrap">__DEVICE__</div>

      <div class="status" id="pill">
        <span class="pulse"></span>
        <span id="statusText">Esperando consola</span>
      </div>

      <p class="hint" id="hint">
        Conecta el micro-USB al Mac, mantén pulsado <kbd>Reset</kbd> y enciende la consola.
      </p>

      <div class="meta">
        <span>CLV-001 · Allwinner R16</span>
        <span id="metaRight">—</span>
      </div>
      <div class="credit">
        <img class="creditlogo" src="/logo.png" alt="">
        <span>desarrollado por <span class="who">@Retsel</span></span>
      </div>
    </aside>

    <main class="main">
      <div class="nav">
        <button data-view="install" class="on">Instalación</button>
        <button data-view="library">Biblioteca</button>
        <span class="navright" id="navSel"></span>
      </div>
      <section class="view" id="view-install">
      <div class="head">
        <div>
          <h1 id="headTitle">Conectar consola</h1>
          <div class="sub" id="headSub">Paso 1 de 4 · detección por USB</div>
        </div>
        <div class="badge" id="eta">≈ 2 min</div>
      </div>

      <div class="steps" id="steps">
        <div class="step" data-index="1"><div class="n">1</div><div class="lab">Conectar USB</div></div>
        <div class="step" data-index="2"><div class="n">2</div><div class="lab">Detectar FEL</div></div>
        <div class="step" data-index="3"><div class="n">3</div><div class="lab">Backup kernel</div></div>
        <div class="step" data-index="4"><div class="n">4</div><div class="lab">Instalar mod</div></div>
      </div>

      <section class="card">
        <div class="ring">
          <svg width="128" height="128" viewBox="0 0 128 128">
            <circle cx="64" cy="64" r="56" fill="none" stroke="rgba(255,255,255,.07)" stroke-width="8"/>
            <circle id="ringfill" cx="64" cy="64" r="56" fill="none" stroke="url(#grad)" stroke-width="8"
                    stroke-linecap="round" stroke-dasharray="351.86" stroke-dashoffset="351.86" style="opacity:0"/>
            <defs>
              <linearGradient id="grad" x1="0" y1="0" x2="1" y2="1">
                <stop offset="0" stop-color="#C9383F"/><stop offset="1" stop-color="#F0565C"/>
              </linearGradient>
            </defs>
          </svg>
          <div class="val"><b id="pct">0%</b><small>progreso</small></div>
        </div>
        <div class="detail">
          <h2 id="detailTitle">Buscando la consola en modo FEL</h2>
          <p id="detailDesc">Enciende la consola con Reset pulsado. Tardará unos segundos en aparecer.</p>
          <div class="chips" id="chips"></div>
          <div class="bar"><i id="barfill" style="width:0%"></i></div>
          <div class="warn">
            <svg width="12" height="12" viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.3">
              <path d="M8 5.5v3.2M8 11.2h.01"/><circle cx="8" cy="8" r="6.2"/>
            </svg>
            <span id="warnText">No hace falta ningún driver: macOS lo detecta directamente.</span>
          </div>
        </div>
      </section>

      <section class="log">
        <header><span class="livedot"></span> Registro <span class="right">USB · FEL</span></header>
        <pre id="log"></pre>
      </section>

      <div class="foot">
        <span class="note" id="note">Puedes cancelar sin riesgo: todavía no se ha escrito nada.</span>
        <div class="actions">
          <button class="btn ghost" id="btnLog">Ver registro</button>
          <button class="btn ghost" id="btnCancel" hidden>Cancelar</button>
          <button class="btn primary" id="btnVerify" hidden>Verificar consola</button>
          <button class="btn primary" id="btnStart">Buscar consola</button>
          <button class="btn primary" id="btnBusy" disabled hidden>Instalando…</button>
          <button class="btn primary" id="btnInstall" hidden>Instalar hakchi</button>
          <button class="btn primary" id="btnFinish" hidden>Finalizar</button>
        </div>
      </div>
      </section>

      <section class="view" id="view-library" hidden>
        <div class="head">
          <div>
            <h1>Biblioteca</h1>
            <div class="sub" id="libPath">~/Documents/hakchi/roms</div>
          </div>
          <div class="actions">
            <div class="seg" id="libMode">
              <button data-m="grid" class="on">Carátulas</button>
              <button data-m="list">Lista</button>
            </div>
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
            <button class="btn ghost" id="libAll">Seleccionar todo</button>
            <button class="btn ghost" id="libClear">Quitar todo</button>
            <button class="btn primary" id="libSave">Guardar selección</button>
          </div>
        </div>
      </section>
    </main>
  </div>
</div>

<div class="modal" id="modalInstall" hidden>
  <div class="modalcard">
    <h3>Instalar hakchi</h3>
    <p>Se escribirán <b>uboot</b> y el <b>kernel</b> en la consola. No desconectes el cable ni apagues hasta que termine. El backup del kernel ya está guardado.</p>
    <div class="actions">
      <button class="btn ghost" id="modalCancel">Cancelar</button>
      <button class="btn primary" id="modalConfirm">Instalar</button>
    </div>
  </div>
</div>

<script>
(() => {
  const $ = s => document.querySelector(s);
  const body = document.body;
  if (new URLSearchParams(location.search).has('app')) body.classList.add('app');
  const pct = $('#pct');
  const bar = $('#barfill');
  const ring = $('#ringfill');
  const chips = $('#chips');
  const logEl = $('#log');
  const pill = $('#pill');
  const statusText = $('#statusText');
  const mode = $('#mode');
  const steps = [...document.querySelectorAll('.step')];
  const C = 2 * Math.PI * 56;

  let current = 'waiting';
  let partialDone = false;
  let hasDevice = false;
  let usbStatus = 'none';
  let verified = false;
  let activeStep = 1;

  const stepTitles = ['Conectar USB', 'Detectar FEL', 'Backup kernel', 'Instalar mod'];

  function esc(s) {
    return String(s).replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
  }

  function applyUsb(status, product) {
    usbStatus = status;
    if (current === 'running' || current === 'done') return;

    if (product) $('#metaRight').textContent = product;

    if (status === 'fel') {
      hasDevice = true;
      if (verified) {
        pill.classList.add('connected');
        body.classList.add('device-on');
        statusText.textContent = 'Consola conectada';
        $('#hint').innerHTML = 'Board verificado. Lista para el siguiente paso.';
        $('#btnVerify').hidden = true;
        $('#btnStart').hidden = false;
        $('#btnStart').textContent = 'Hacer backup';
        $('#detailTitle').textContent = 'Consola verificada';
        $('#detailDesc').textContent = 'Board ' + ($('#metaRight').textContent || '') + ' · lista para el backup del kernel.';
      } else {
        pill.classList.remove('connected');
        body.classList.remove('device-on');
        statusText.textContent = 'FEL detectado';
        $('#hint').innerHTML = 'Consola en modo FEL. Verifica el board antes de continuar.';
        $('#btnVerify').hidden = false;
        $('#btnStart').hidden = true;
        $('#detailTitle').textContent = 'Consola en modo FEL';
        $('#detailDesc').textContent = 'Verifica el board para continuar. No se ha escrito nada.';
      }
    } else if (status === 'normal') {
      hasDevice = false;
      verified = false;
      pill.classList.remove('connected');
      body.classList.remove('device-on');
      statusText.textContent = 'Consola encendida';
      $('#hint').innerHTML = 'Está en modo normal. Apágala, mantén <kbd>Reset</kbd> y enciende para entrar en FEL.';
      $('#btnVerify').hidden = true;
      $('#btnStart').hidden = false;
      $('#btnStart').textContent = 'Buscar consola';
      $('#detailTitle').textContent = 'Consola en modo normal';
      $('#detailDesc').textContent = 'Apágala y enciende con Reset para entrar en modo FEL.';
    } else {
      hasDevice = false;
      verified = false;
      pill.classList.remove('connected');
      body.classList.remove('device-on');
      statusText.textContent = 'Esperando consola';
      $('#hint').innerHTML = 'Conecta el micro-USB al Mac, mantén pulsado <kbd>Reset</kbd> y enciende la consola.';
      $('#btnVerify').hidden = true;
      $('#btnStart').hidden = false;
      $('#btnStart').textContent = 'Buscar consola';
      $('#detailTitle').textContent = 'Buscando la consola en modo FEL';
      $('#detailDesc').textContent = 'Enciende la consola con Reset pulsado. Tardará unos segundos en aparecer.';
    }
  }

  function setScreen(state) {
    current = state;
    body.dataset.state = state === 'running' ? 'working' : state;

    const running = state === 'running';
    const done = state === 'done';

    $('#headTitle').textContent = done
      ? (partialDone ? 'Copia de seguridad lista' : 'Todo listo')
      : running ? 'Instalando hakchi' : 'Conectar consola';
    $('#headSub').textContent = done
      ? 'Paso 4 de 4 · completado'
      : `Paso ${activeStep} de 4 · ${stepTitles[activeStep - 1]}`;
    $('#eta').textContent = done ? 'completado' : '≈ 2 min';

    $('#btnStart').hidden = state !== 'waiting';
    $('#btnCancel').hidden = !running;
    $('#btnBusy').hidden = !running;
    $('#btnInstall').hidden = !(done && partialDone);
    $('#btnFinish').hidden = !(done && !partialDone);
    $('#btnLog').hidden = !done;

    $('#warnText').textContent = done
      ? 'Copia de seguridad guardada en dumps/.'
      : running
        ? 'Si se interrumpe, el kernel original se puede restaurar.'
        : 'No hace falta ningún driver: macOS lo detecta directamente.';

    if (done) {
      statusText.textContent = partialDone ? 'Backup completado' : 'Instalación completa';
      $('#hint').innerHTML = partialDone
        ? 'Kernel original guardado. Ya puedes instalar hakchi.'
        : 'Ya puedes desconectar y enchufar la consola al televisor.';
      $('#note').textContent = partialDone
        ? 'La instalación escribe uboot y boot2: no desconectes.'
        : 'Consola lista para jugar.';
    } else if (running) {
      statusText.textContent = hasDevice ? 'Consola conectada' : 'Esperando consola';
      $('#hint').innerHTML = hasDevice
        ? 'No desconectes el cable ni apagues la consola hasta que terminemos.'
        : 'Conecta el micro-USB al Mac, mantén pulsado <kbd>Reset</kbd> y enciende la consola.';
      $('#note').textContent = 'El proceso es reversible: guardamos el kernel original antes de tocar nada.';
    } else {
      statusText.textContent = 'Esperando consola';
      $('#hint').innerHTML = 'Conecta el micro-USB al Mac, mantén pulsado <kbd>Reset</kbd> y enciende la consola.';
      $('#note').textContent = 'Puedes cancelar sin riesgo: todavía no se ha escrito nada.';
    }

    if (state === 'waiting') applyUsb(usbStatus);
  }

  function setStep(index, status) {
    const el = steps[index - 1];
    if (!el) return;
    el.classList.toggle('done', status === 'done');
    el.classList.toggle('active', status === 'active');
    el.classList.toggle('pending', status === 'pending');
    el.querySelector('.n').textContent = status === 'done' ? '✓' : index;

    if (status === 'active') {
      activeStep = index;
      if (current === 'running') {
        $('#headSub').textContent = `Paso ${index} de 4 · ${stepTitles[index - 1]}`;
      }
    }
  }

  function setProgress(percent, title, desc, list) {
    const v = Math.max(0, Math.min(100, Number(percent) || 0));
    pct.textContent = Math.round(v) + '%';
    bar.style.width = v + '%';
    ring.style.strokeDashoffset = C * (1 - v / 100);
    ring.style.opacity = v === 0 ? 0 : 1;

    if (title) $('#detailTitle').textContent = title;
    if (desc) $('#detailDesc').textContent = desc;

    chips.innerHTML = '';
    for (const c of list || []) {
      const span = document.createElement('span');
      span.className = 'chip';
      span.textContent = c;
      chips.appendChild(span);
    }
  }

  function appendLog(ev) {
    const placeholder = logEl.querySelector('.placeholder');
    if (placeholder) placeholder.remove();

    const line = document.createElement('div');
    line.className = 'line';
    const msg = esc(ev.message).replace(/^ /, '&nbsp;');
    line.innerHTML =
      `<span class="dimc">[${esc(ev.time || '')}]</span> ` +
      `<span class="k">${esc(ev.tag || '')}</span> ` +
      `<span class="${ev.level === 'ok' ? 'ok' : ev.level === 'err' ? 'err' : ev.level === 'warn' ? 'warnc' : ev.level === 'debug' ? 'dimc' : ''}">${msg}</span>`;
    logEl.appendChild(line);
    logEl.scrollTop = logEl.scrollHeight;
  }

  function handle(ev) {
    switch (ev.type) {
      case 'snapshot':
        mode.textContent = ev.demo ? 'demo' : 'live';
        usbStatus = (ev.usb && ev.usb.status) || 'none';
        verified = !!(ev.usb && ev.usb.verified);
        hasDevice = !!ev.device;
        pill.classList.toggle('connected', hasDevice);
        body.classList.toggle('device-on', hasDevice);
        $('#metaRight').textContent = ev.device || '—';
        steps.forEach((_, i) => setStep(i + 1, 'pending'));
        ev.steps.forEach(s => setStep(s.index, s.status));
        setProgress(ev.percent, ev.title, ev.desc, ev.chips);
        logEl.innerHTML = '';
        ev.logs.forEach(appendLog);
        if (!ev.logs.length) {
          logEl.innerHTML = '<div class="line placeholder">sin actividad todavía</div>';
        }
        setScreen(ev.state);
        break;

      case 'state':
        if (ev.state === 'waiting') {
          hasDevice = false;
          verified = false;
          pill.classList.remove('connected');
          body.classList.remove('device-on');
        }
        setScreen(ev.state);
        if (ev.desc) $('#detailDesc').textContent = ev.desc;
        break;

      case 'step':
        setStep(ev.index, ev.status);
        break;

      case 'progress':
        setScreen('running');
        setProgress(ev.percent, ev.title, ev.desc, ev.chips);
        break;

      case 'device':
        hasDevice = true;
        verified = true;
        pill.classList.add('connected');
        body.classList.add('device-on');
        $('#btnVerify').hidden = true;
        $('#metaRight').textContent = ev.board;
        statusText.textContent = 'Consola conectada';
        break;

      case 'usb':
        applyUsb(ev.status, ev.product);
        break;

      case 'log':
        appendLog(ev);
        break;

      case 'done':
        partialDone = !!ev.partial;
        setScreen('done');
        break;
    }
  }

  if (new URLSearchParams(location.search).has('snapshot')) {
    fetch('/api/snapshot').then(r => r.text()).then(t => handle(JSON.parse(t)));
  } else {
    const es = new EventSource('/events');
    es.onmessage = e => {
      try { handle(JSON.parse(e.data)); } catch (err) { console.error(err, e.data); }
    };
  }

  async function post(path, body) {
    try {
      await fetch(path, {
        method: 'POST',
        headers: body ? { 'Content-Type': 'application/json' } : undefined,
        body: body ? JSON.stringify(body) : undefined
      });
    } catch (err) { console.error(err); }
  }

  $('#btnStart').addEventListener('click', () => post('/api/start'));
  $('#btnVerify').addEventListener('click', () => post('/api/verify'));

  $('#btnInstall').addEventListener('click', () => { $('#modalInstall').hidden = false; });
  $('#modalCancel').addEventListener('click', () => { $('#modalInstall').hidden = true; });
  $('#modalConfirm').addEventListener('click', () => {
    $('#modalInstall').hidden = true;
    post('/api/install', { confirm: true });
  });
  $('#btnCancel').addEventListener('click', () => post('/api/cancel'));
  $('#btnFinish').addEventListener('click', () => { if (window.hakchiClose) window.hakchiClose(); });
  $('#btnLog').addEventListener('click', () => logEl.scrollIntoView({ behavior: 'smooth' }));

  // ---- biblioteca ----
  const lib = { games: [], selected: new Set(), capacity: 0, reserved: 0, loaded: false, q: '', platform: 'all', compat: false, mode: 'grid', limit: 120 };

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
      lib.limit = 120;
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
    const visible = games.slice(0, lib.limit);
    list.className = 'liblist' + (lib.mode === 'grid' ? ' grid' : '');
    list.innerHTML = '';

    if (!lib.games.length) {
      const empty = document.createElement('div');
      empty.className = 'empty';
      empty.innerHTML = '<img class="emptylogo" src="/logo.png" alt="">' +
        '<div class="emptytitle">No hay ROMs todavía</div>' +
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
    } else if (lib.mode === 'grid') {
      for (const game of visible) list.appendChild(tileFor(game));
    } else {
      for (const game of visible) list.appendChild(rowFor(game));
    }

    if (games.length > visible.length) {
      const more = document.createElement('button');
      more.className = 'btn ghost more';
      more.textContent = 'Mostrar más · ' + (games.length - visible.length) + ' restantes';
      more.addEventListener('click', () => {
        const top = list.scrollTop;
        lib.limit += 120;
        renderLibrary();
        list.scrollTop = top;
      });
      list.appendChild(more);
    }

    updateStats();
  }

  function hueOf(text) {
    let h = 0;
    for (let i = 0; i < text.length; i++) h = (h * 31 + text.charCodeAt(i)) % 360;
    return h;
  }

  function monogram(title) {
    const words = title.replace(/[^A-Za-z0-9]+/g, ' ').trim().split(' ').filter(Boolean);
    if (!words.length) return '?';
    if (words.length === 1) return words[0].slice(0, 2).toUpperCase();
    return (words[0][0] + words[1][0]).toUpperCase();
  }

  function tileFor(game) {
    const tile = document.createElement('div');
    tile.className = 'tile' + (lib.selected.has(game.id) ? ' sel' : '') + (game.compatible ? '' : ' bad');

    const art = document.createElement('div');
    art.className = 'art';

    const addFallback = () => {
      art.classList.add('noart');
      const fb = document.createElement('div');
      fb.className = 'fallback ' + game.platform.toLowerCase();
      const hue = hueOf(game.title);
      fb.style.background = 'linear-gradient(160deg, hsl(' + hue + ' 30% 24%), hsl(' + hue + ' 34% 12%))';
      const label = document.createElement('span');
      label.className = 'fbtitle';
      label.textContent = game.title;
      fb.appendChild(label);
      art.appendChild(fb);
    };

    if (game.cover) {
      const img = document.createElement('img');
      img.alt = '';
      img.loading = 'lazy';
      img.src = game.cover;
      img.addEventListener('load', () => {
        if (img.naturalWidth > img.naturalHeight) art.classList.add('shot');
      });
      img.addEventListener('error', () => { img.remove(); addFallback(); });
      art.appendChild(img);
    } else {
      addFallback();
    }

    const badge = document.createElement('div');
    badge.className = 'badge';
    badge.textContent = game.platform;

    const check = document.createElement('div');
    check.className = 'check';
    check.textContent = '✓';

    const name = document.createElement('div');
    name.className = 'name';
    name.textContent = game.title;

    art.append(badge, check, name);

    const meta = document.createElement('div');
    meta.className = 'meta';
    const left = document.createElement('span');
    left.textContent = fmtSize(game.size);
    const right = document.createElement('span');
    right.textContent = game.note || game.region;
    if (game.note) right.className = 'warn';
    meta.append(left, right);

    tile.append(art, meta);
    tile.addEventListener('click', () => {
      if (game.compatible) toggle(game.id, !lib.selected.has(game.id), tile);
    });

    return tile;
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
    document.body.dataset.view = view;
    const title = document.querySelector('.titlebar .title');
    if (title) title.textContent = 'hakchi — ' + (view === 'library' ? 'Biblioteca' : 'Instalación');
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
  $('#libAll').addEventListener('click', () => {
    const games = filteredGames().filter(g => g.compatible);
    for (const g of games) lib.selected.add(g.id);
    renderLibrary();
    queueSave();
    toast('Seleccionados ' + games.length + ' juegos');
  });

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
    lib.limit = 120;
    renderLibrary();
  });
  $('#libCompat').addEventListener('change', e => {
    lib.compat = e.target.checked;
    lib.limit = 120;
    renderLibrary();
  });
  document.querySelectorAll('#libMode button').forEach(b => {
    b.addEventListener('click', () => {
      lib.mode = b.dataset.m;
      lib.limit = 120;
      document.querySelectorAll('#libMode button').forEach(x => x.classList.toggle('on', x === b));
      renderLibrary();
    });
  });

  document.querySelectorAll('#libFilter button').forEach(b => {
    b.addEventListener('click', () => {
      lib.platform = b.dataset.p;
      lib.limit = 120;
      document.querySelectorAll('#libFilter button').forEach(x => x.classList.toggle('on', x === b));
      renderLibrary();
    });
  });

  if (new URLSearchParams(location.search).get('view') === 'library') showView('library');
})();
</script>
</body>
</html>
"""

html = html.replace("__STYLE__", style).replace("__EXTRA__", extra).replace("__DEVICE__", device_svg)
(root / "app.html").write_text(html)
print("app.html", len(html), "bytes")
