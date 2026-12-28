// Package Bank's web half. Runs in Root.html, the document every game page iframe sits in. Draws the bank panel over
// all of them, puts a button in the HUD's tool column (bottom left, above the phone and bag buttons) built like the
// game's buttons there, and while the build shop is open adds a Bank button beside each Refund button of its
// package list and the banked packages under that list, a Bank entry in the click menu of a yard package, and a Pack up
// entry in the click menu of a placed piece of furniture. Talks to the plugin through
// vuplex.postMessage("slmod|packagebank|<verb>") and is driven by window.__slpkgbank. The HUD button, the bridge and
// the checks of the game's pages come from Exiled's Toolkit's page API (window.ExiledToolkit).
(function () {
  if (window.__slpkgbank) return;

  var PREFIX = 'slmod|packagebank|';
  var HUD_CLASS = 'pb-hud-btn';
  // The bank's place in the HUD's tool column when Exiled's Toolkit lays it out in columns of four.
  var DOCK_ORDER = '20';
  var MENU_CLASS = 'pb-menu-btn';
  var PACK_CLASS = 'pb-pack-btn';
  var STYLE_ID = 'pb-style';
  // The name the Toolkit's UI size setting knows this window by.
  var UI_SIZE_NAME = 'PackageBank';
  var SHOP_STYLE_ID = 'pb-shop-style';
  var SHOP_BANK_ID = 'pb-shop-bank';
  var SHOP_BUTTON_CLASS = 'pb-bank-btn';
  var BUSY_TIMEOUT_MS = 5000;
  var SVG_NS = 'http://www.w3.org/2000/svg';
  // A storage box with a lid, drawn on the 24-unit grid the game's HUD icons use.
  var BOX_PATH = 'M3 3h18v5H3V3zm2 2v1h14V5H5zM4 9h16v12H4V9zm2 2v8h12v-8H6zm3 1h6v2H9v-2z';
  // The plugin hands over the words in the game's language before every call (Texts.cs); English stands in until then.
  var ENGLISH = {
    title: 'Package Bank', tip: 'Store packages for later and take them out again', counts: '{0} in the yard, {1} in the bank',
    inYard: 'In the yard', inBankTitle: 'In the bank', inBank: 'In the bank ({0})', bank: 'Bank', takeOut: 'Take out',
    large: 'Large', medium: 'Medium', small: 'Small', story: 'Story Items', defense: 'Defenses', noLimit: 'No limit',
    spotsFree: '{0} free package spots in the yard', 'spotsFree.one': '{0} free package spot in the yard',
    noRefund: 'Not refundable', busy: 'Being moved or installed', notBankable: "Can't be banked",
    full: 'Bank full for this size', shelfFull: 'bank full', noSpot: 'No free package spot',
    noSpotNote: 'No free package spot in the yard. Install, refund or bank a package to make room, then take one out.',
    emptyHome: 'No packages in the yard.', emptyHomeHint: 'Packages you buy in the build shop land here.',
    emptyBank: 'The bank is empty.', emptyBankHint: 'Press Bank on a package in the yard to store it here.',
    emptyShelf: 'Nothing from the {0} shelf here.',
    find: 'Search packages', all: 'All', yardCount: '{0} in the yard', bankAll: 'Bank all', takeAll: 'Take out all',
    noMatch: 'Nothing matches.', noDetails: "A package's details show here.", refund: 'Refund',
    refundFor: 'Refund {0}', spot: 'Build spot', power: 'Power', perTick: '{0} per 10 min', storage: 'Storage',
    slots: '{0} slots', color: 'Color', look: 'Look',
    escClose: 'Esc to close', packUp: 'Pack up', holdsItems: 'Empty it first: it still holds items',
    losesAnimals: 'Take the animals and eggs out first', losesUpgrades: 'Its upgrades would be lost',
    losesDogHome: "Your dog's only doghouse: place another one first",
    noRoom: 'No free package spot, and no room in the bank',
    packToBank: 'Goes into the bank: the yard has no free package spot',
    storyWarn: 'The story uses this. Install it again if the story gets stuck.'
  };

  // filter: the shelf key both lists are narrowed to, or null for all of them. find: what the search box narrows them to.
  // pick: the row the details are about, as { side, kind }.
  // menu: the click menu on a yard package, pack: the click menu on a placed piece of furniture.
  var state = { data: emptyData(), isOpen: false, isLive: false, shop: null, menu: null, pack: null, filter: null, find: '', pick: null };
  var ui = null;
  var isBusy = false;
  var busyTimer = 0;
  var shopVersion = 0;
  var hasReportedHudPlaced = false;
  var hasReportedShopPatched = false;

  // The Toolkit's page API. The game can run its script after this one, so this stays null until it has; the HUD
  // button, the checks of the shop and the click menu, and the messages to the plugin start then.
  var etk = null;
  // The Package Bank button in the HUD's tool column. The Toolkit keeps it there and writes changes into it in place.
  var hudButton = null;
  // The Toolkit's checks of the build shop and the click menu, which hand those pages to patchShop and patchMenu.
  var shopWatch = null;
  var menuWatch = null;

  function emptyData() {
    return { limited: true, spots: 0, sizes: [], home: [], bank: [], takeWhy: null, shop: null };
  }

  // A count line (Texts.PageCounts) has its count first and picks its form from it with the Toolkit's text.js.
  function say(key) {
    var words = window.__slpkgbankWords || ENGLISH;

    if (words[key + '.one'] !== undefined && window.ExiledText) return window.ExiledText.countNamed.apply(null, [words, key, Number(arguments[1])].concat(Array.prototype.slice.call(arguments, 2)));

    var text = words[key] || ENGLISH[key] || key;

    for (var i = 1; i < arguments.length; i++) text = text.split('{' + (i - 1) + '}').join(String(arguments[i]));

    return text;
  }

  // Through the Toolkit's bridge. Nothing goes before its page API is there; the page says it is ready once it is.
  function send(message) {
    if (etk) etk.send(PREFIX, message);
  }

  // Runs fn with the Toolkit's page API: at once when its script ran first, else when it runs.
  function withToolkit(fn) {
    (window.ExiledToolkitReady = window.ExiledToolkitReady || []).push(fn);
  }

  // The game keeps the web view's keyboard off, so the plugin turns it on while a text box has focus.
  function typing(box) {
    if (state.typing === box) return;

    state.typing = box;
    send('focus|' + (box ? '1' : '0'));
  }

  // One press at a time: a double click would otherwise bank two packages. Every press is answered by a status line,
  // which frees the buttons; the timer frees them anyway if that answer never comes.
  function sendAction(message) {
    if (isBusy) return;

    isBusy = true;
    clearTimeout(busyTimer);
    busyTimer = setTimeout(clearBusy, BUSY_TIMEOUT_MS);
    send(message);
  }

  function clearBusy() {
    isBusy = false;
    clearTimeout(busyTimer);
  }

  function el(tag, className, text) {
    return make(document, tag, className, text);
  }

  function make(doc, tag, className, text) {
    var node = doc.createElement(tag);

    if (className) node.className = className;
    if (text != null) node.textContent = text;

    return node;
  }

  function button(doc, text, action, args, isEnabled, className) {
    var node = make(doc, 'button', className, text);
    node.setAttribute('data-act', action);

    if (args != null) node.setAttribute('data-args', String(args));
    if (!isEnabled) node.disabled = true;

    return node;
  }

  // A broken icon path swaps to the first-letter placeholder; error events do not bubble, so this listens in capture.
  function swapBrokenIcon(e) {
    var img = e.target;

    if (img && img.tagName === 'IMG' && img.parentNode) img.parentNode.textContent = img.getAttribute('data-letter') || '?';
  }

  function icon(doc, item, className) {
    var box = make(doc, 'div', className);
    var letter = String(item.name || '?').charAt(0).toUpperCase();

    if (item.icon) {
      var img = make(doc, 'img');
      img.setAttribute('data-letter', letter);
      img.src = fromRoot(item.icon);
      box.appendChild(img);
    } else {
      box.textContent = letter;
    }

    return box;
  }

  // Icon paths are relative to the WebUI folder, where Root.html sits. A game page iframe (the shop is in
  // UI/BuildShop/) would read them from its own folder, so they are made whole against the root page first.
  function fromRoot(path) {
    var href = String(location.href || '').split(/[?#]/)[0];

    return href.slice(0, href.lastIndexOf('/') + 1) + path;
  }

  // ===== The window =====

  function look() {
    return window.ExiledLook;
  }

  function put(parent) {
    for (var i = 1; i < arguments.length; i++) {
      if (arguments[i]) parent.appendChild(arguments[i]);
    }

    return parent;
  }

  function write(node, content) {
    look().text(node, content);

    return node;
  }

  // Words that stay the same until the game's language changes. drawWords writes them.
  function word(node, key) {
    ui.words.push([node, key]);

    return node;
  }

  function drawWords() {
    ui.words.forEach(function (pair) {
      if (pair[0].tagName === 'INPUT') look().attr(pair[0], 'placeholder', say(pair[1]));
      else write(pair[0], say(pair[1]));
    });
  }

  function act(node, action, args) {
    look().attr(node, 'data-act', action);
    look().attr(node, 'data-args', args);

    return node;
  }

  // An icon in a box of a fixed size. Without a picture, or with a broken one, the box shows the name's first letter.
  function pic(size) {
    var node = el('span', 'pb-pic ' + size);

    node.pbSize = size;
    node.pbImg = node.appendChild(el('img'));

    return node;
  }

  // Drawn again only for another picture, so one found broken stays a letter.
  function drawPic(node, item) {
    var is = (item.icon || '') + '|' + item.name;

    if (node.pbIs === is) return;

    node.pbIs = is;
    look().cls(node, 'pb-pic ' + node.pbSize + (item.icon ? '' : ' none'));
    look().attr(node, 'data-letter', String(item.name || '?').charAt(0).toUpperCase());
    look().img(node.pbImg, item.icon || '');
  }

  function onBrokenPicture(e) {
    var box = e.target && e.target.tagName === 'IMG' && e.target.parentNode;

    if (box && box.pbSize) look().cls(box, 'pb-pic ' + box.pbSize + ' none');
  }

  var CSS = [
    '#pb-root{z-index:2147483000}',
    '.pb-win{width:min(1400px,96vw);height:min(800px,92vh)}',
    '.pb-logo{color:#ffc933}.pb-logo svg{fill:currentColor}',
    '.pb-pic{position:relative;display:inline-flex;align-items:center;justify-content:center;flex:none;color:#a9a196;font-weight:700}',
    '.pb-pic img{width:100%;height:100%;object-fit:contain}',
    '.pb-pic.none img{display:none}',
    '.pb-pic.none::after{content:attr(data-letter)}',
    '.p46{width:46px;height:46px;font-size:20px}.p96{width:96px;height:96px;font-size:36px}',
    '.pb-grow{flex:1;min-width:0}',
    // The shelves
    '.pb-left{width:250px}',
    '.pb-left .ex-find{flex:none;margin:0 0 10px}',
    '.pb-clear{min-width:22px;height:22px;padding:0;border-radius:6px;font-size:12px}',
    '.pb-shelf{display:block;width:100%;height:auto;padding:9px 12px;margin-bottom:4px;border:0;border-radius:8px;background:none;color:inherit;font:inherit;text-align:left;cursor:pointer}',
    '.pb-shelf:hover{background:#ffffff0d}.pb-shelf.on{background:#51442f}',
    '.pb-shelf div{display:flex;align-items:baseline;gap:8px}',
    '.pb-shelf div span{flex:1;min-width:0}.pb-shelf b{font-size:15px}.pb-shelf small{color:#a9a196;font-size:12px}',
    '.pb-shelf .ex-bar{display:block;height:6px;margin-top:6px}',
    '.pb-shelf.full b{color:#ff8a78}',
    // The yard and the bank
    '.pb-yard{border-right:1px solid #ffffff1c}',
    '.pb-col>.ex-h{flex:none;min-height:32px}',
    '.pb-col .ex-scroll{padding-bottom:12px}',
    '.pb-warn{flex:none;margin-bottom:8px;padding:8px 10px;border-radius:8px;background:#443417;color:#ffe2ad}',
    '.pb-group{margin-bottom:12px}.pb-group .ex-h{margin-bottom:6px}',
    '.pb-group .ex-row{min-height:60px;margin-bottom:4px;contain:content}.pb-group .ex-row.on{background:#51442f}',
    '.pb-group .ex-two>*{white-space:normal}',
    '.pb-line{display:flex;flex-wrap:wrap;column-gap:10px}.pb-line span:empty{display:none}',
    '.pb-dot{display:inline-block;flex:none;align-self:center;width:12px;height:12px;margin-right:-5px;border-radius:50%;border:1px solid #ffffff55}',
    '.pb-n{flex:none;font-size:15px}',
    '.pb-empty b,.pb-empty span{display:block}',
    // The picked package
    '.pb-det{width:330px;padding:14px 8px 0 14px}',
    '.pb-det .ex-scroll{display:flex;flex-direction:column;gap:12px;padding-bottom:12px}.pb-det .ex-scroll>*{flex:none}',
    '.pb-top{display:flex;align-items:center;gap:12px}',
    '.pb-top .ex-name{white-space:normal}',
    '.pb-des{color:#cfc7ba;line-height:1.45}',
    '.pb-fact{display:flex;align-items:baseline;gap:12px;padding:7px 0;border-bottom:1px solid #ffffff12}',
    '.pb-fact span{flex:none;color:#a9a196}.pb-fact b{flex:1;min-width:0;text-align:right;font-weight:400}',
    '.pb-fact .pb-dot{margin:0 -4px 0 0}',
    '.pb-do{display:flex;flex-direction:column;gap:6px}.pb-do button{width:100%}'
  ].join('\n');

  // Rows drawn at first and added each time a list is scrolled near its end.
  var ROW_STEP = 40;

  function build() {
    if (ui && document.body.contains(ui.root)) return;

    var root = el('div', 'ex-ui ex-mask');

    root.id = 'pb-root';
    root.style.display = 'none';
    ui = { root: root, win: el('div', 'ex-win pb-win unity-interactive'), sub: el('div', 'ex-sub'), spots: el('span', 'ex-fig pb-spots'), status: el('div', 'ex-say'), words: [], seenWords: null };

    put(ui.win,
      put(el('div', 'ex-head'), put(el('div', 'ex-logo pb-logo'), svgIcon(document, '', BOX_PATH)), put(el('div'), word(el('div', 'ex-title'), 'title'), ui.sub),
        el('div', 'ex-gap'), ui.spots, act(el('button', 'ex-x', 'X'), 'close')),
      put(el('div', 'ex-cols'), buildLeft(), buildList('home', 'pb-yard', 'inYard', 'bankAll'), buildList('bank', '', 'inBankTitle', 'takeAll'), buildDetails()),
      put(el('div', 'ex-foot'), ui.status, el('div', 'ex-gap'), word(el('span', 'ex-soft'), 'escClose')));
    root.appendChild(ui.win);
    document.body.appendChild(root);

    root.addEventListener('click', onClick);
    root.addEventListener('input', onInput);
    root.addEventListener('focusin', function (e) { typing(e.target.tagName === 'INPUT' ? e.target : null); });
    root.addEventListener('focusout', function () { typing(null); });
    // Clicks inside the window must not reach the game pages underneath; the mask itself closes nothing on purpose.
    root.addEventListener('mousedown', function (e) { e.stopPropagation(); });
    // Error events do not bubble, so they are caught on the way down.
    root.addEventListener('error', onBrokenPicture, true);

    if (etk) dressWindow();
  }

  // The window's style, and the player's UI size from the Toolkit. The full-screen mask always fills the screen, so the
  // window on it is what must fit. A window drawn before the Toolkit arrived gets both when it does.
  function dressWindow() {
    look().dress(document);
    etk.addStyle(document, STYLE_ID, CSS);
    etk.size(ui.root, { mod: UI_SIZE_NAME, fit: ui.win });
  }

  function buildLeft() {
    ui.find = word(el('input'), 'find');
    ui.clear = act(el('button', 'ex-btn pb-clear', 'X'), 'clear');
    ui.shelves = el('div', 'ex-scroll');

    return put(el('div', 'ex-side pb-left'), put(el('div', 'ex-find'), ui.find, ui.clear), ui.shelves);
  }

  // side: the view's list this column draws, 'home' or 'bank'.
  function buildList(side, className, title, all) {
    var bits = ui[side] = { side: side, count: el('em'), all: el('button', 'ex-btn'), scroll: el('div', 'ex-scroll'), groups: el('div'), empty: el('div', 'ex-note pb-empty'), shown: ROW_STEP };
    var warn = side === 'bank' ? ui.noSpot = word(el('div', 'pb-warn'), 'noSpotNote') : null;

    word(bits.all, all);
    act(bits.all, 'all', side);
    put(bits.empty, bits.emptyLine = el('b'), bits.emptyHint = el('span'));
    put(bits.scroll, bits.groups, bits.empty);
    bits.grow = look().grow(bits.scroll, function () { moreRows(bits); });

    return put(el('div', 'ex-main pb-col ' + className), put(el('div', 'ex-h'), word(el('span'), title), bits.count, el('i', 'pb-grow'), bits.all), warn, bits.scroll);
  }

  function buildDetails() {
    var bits = ui.det = {
      top: el('div', 'pb-top'), pic: pic('p96'), name: el('div', 'ex-name'), shelf: el('div', 'ex-soft'), des: el('div', 'pb-des'), facts: el('div'),
      why: el('div', 'pb-warn'), acts: el('div', 'pb-do'), one: el('button', 'ex-go'), all: el('button', 'ex-btn'), none: el('div', 'ex-note')
    };

    word(bits.none, 'noDetails');
    put(bits.top, bits.pic, put(el('div', 'pb-grow'), bits.name, bits.shelf));
    put(bits.acts, bits.one, bits.all);

    return put(el('div', 'ex-det pb-det'), put(el('div', 'ex-scroll'), bits.none, bits.top, bits.acts, bits.why, bits.des, bits.facts));
  }

  // What the window does by itself. The plugin never hears of these.
  var LOCAL = {
    shelf: function (key) {
      state.filter = key && state.filter !== key ? key : null;
      restart();
    },
    clear: function () {
      ui.find.value = '';
      search('');
    },
    pick: function (args) {
      var at = args.indexOf(':');

      state.pick = { side: args.slice(0, at), kind: args.slice(at + 1) };
      render();
    }
  };

  function onClick(e) {
    var target = e.target.closest('[data-act]');

    if (!target) return;

    e.stopPropagation();

    if (target.disabled) return;

    var action = target.getAttribute('data-act');
    var args = target.getAttribute('data-args');

    if (LOCAL[action]) LOCAL[action](args);
    // Closing the window gets no status line back, so it must not hold the buttons busy.
    else if (action === 'close') send(action);
    else if (action === 'all') moveAll(args, movable(args));
    else if (action === 'group') moveAll(args, ui.picked.items);
    else sendAction(args ? action + '|' + args : action);
  }

  function onInput(e) {
    if (e.target === ui.find) search(ui.find.value);
  }

  function search(text) {
    state.find = text.trim().toLowerCase();
    restart();
  }

  function restart() {
    ui.home.shown = ui.bank.shown = ROW_STEP;
    ui.home.scroll.scrollTop = ui.bank.scroll.scrollTop = 0;
    render();
  }

  function moreRows(bits) {
    if (bits.shown >= bits.total) return;

    bits.shown += ROW_STEP;
    drawList(bits);
    bits.grow.again();
  }

  function idOf(item) {
    return item.id !== undefined ? item.id : item.slot;
  }

  // One message for the lot; the plugin moves them one a frame and answers with one line.
  function moveAll(side, items) {
    if (items.length) sendAction((side === 'home' ? 'storeall|' : 'takeall|') + items.map(idOf).join(','));
  }

  // What a list's button above it moves: everything the shelf and the search leave in that can go.
  function movable(side) {
    var items = [];

    ui[side].groups.pbShelves.forEach(function (shelf) {
      shelf.rows.forEach(function (row) { if (!row.why) items = items.concat(row.items); });
    });

    return items;
  }

  // Packages that are the same in every way the player can tell share a row. The part before the reason is the same in
  // the yard and in the bank, so a package stays picked when it moves.
  function kindOf(item) {
    return [item.cfg, item.hex || '', item.look || '', item.looted ? 1 : 0, item.refund == null ? '' : item.refund].join('/');
  }

  function whyOf(side, item) {
    return side === 'home' ? item.why : state.data.takeWhy;
  }

  function sortOut(side) {
    var byShelf = {};
    var rows = {};

    state.data[side].forEach(function (item) {
      if (state.filter && item.size !== state.filter) return;
      if (state.find && String(item.name).toLowerCase().indexOf(state.find) < 0) return;

      var kind = kindOf(item);
      var why = whyOf(side, item) || '';
      var key = side + ':' + kind + ':' + why;

      if (rows[key]) {
        rows[key].items.push(item);

        return;
      }

      rows[key] = { key: key, side: side, kind: kind, why: why, item: item, items: [item] };
      (byShelf[item.size] = byShelf[item.size] || []).push(rows[key]);
    });

    // A piece on no shelf (it can't be banked) goes last.
    return state.data.sizes.map(function (size) { return size.key; }).concat(['null']).filter(function (key) { return byShelf[key]; }).map(function (key) {
      return { key: key, rows: byShelf[key] };
    });
  }

  function render() {
    if (ui.seenWords !== window.__slpkgbankWords || !ui.hasWords) {
      ui.seenWords = window.__slpkgbankWords;
      ui.hasWords = true;
      drawWords();
    }

    var data = state.data;

    write(ui.sub, say('counts', data.home.length, data.bank.length));
    write(ui.spots, say('spotsFree', data.spots));
    look().cls(ui.spots, 'ex-fig pb-spots' + (data.spots > 0 ? '' : ' ex-bad'));
    look().show(ui.noSpot, data.takeWhy === 'noSpot' && data.bank.length > 0);
    look().show(ui.clear, state.find !== '');
    drawShelves();
    ui.home.groups.pbShelves = sortOut('home');
    ui.bank.groups.pbShelves = sortOut('bank');
    ui.picked = findPicked();

    ['home', 'bank'].forEach(function (side) {
      drawList(ui[side]);
      look().off(ui[side].all, movable(side).length === 0);
    });

    drawDetails();
  }

  function sizeOf(key) {
    return state.data.sizes.filter(function (size) { return size.key === key; })[0];
  }

  function isFull(size) {
    return !!size && size.cap != null && size.used >= size.cap;
  }

  function drawShelves() {
    var inYard = {};

    state.data.home.forEach(function (item) { inYard[item.size] = (inYard[item.size] || 0) + 1; });
    look().list(ui.shelves, [{ key: '', used: state.data.bank.length, cap: null, yard: state.data.home.length }].concat(state.data.sizes), function (size) { return size.key; }, makeShelf, function (node, size) {
      var bits = node.pbBits;

      look().cls(node, 'pb-shelf' + ((state.filter || '') === size.key ? ' on' : '') + (isFull(size) ? ' full' : ''));
      act(node, 'shelf', size.key);
      write(bits.name, say(size.key || 'all'));
      write(bits.used, size.cap == null ? size.used : size.used + ' / ' + size.cap);
      write(bits.yard, say('yardCount', size.key ? inYard[size.key] || 0 : size.yard));
      write(bits.limit, size.key && size.cap == null ? say('noLimit') : '');
      look().show(bits.bar, size.cap != null);
      look().cls(bits.bar, 'ex-bar' + (isFull(size) ? ' bad' : ''));

      if (size.cap != null) look().bar(bits.bar, size.cap > 0 ? size.used / size.cap : 1);
    });
  }

  function makeShelf() {
    var node = el('button');
    var bits = node.pbBits = { name: el('span'), used: el('b'), yard: el('span'), limit: el('small'), bar: el('div', 'ex-bar') };

    bits.bar.appendChild(el('i'));

    return put(node, put(el('div'), bits.name, bits.used), put(el('small'), put(el('div'), bits.yard, bits.limit)), bits.bar);
  }

  function drawList(bits) {
    var left = bits.shown;
    var count = 0;
    var total = 0;
    var shelves = [];

    bits.groups.pbShelves.forEach(function (shelf) {
      var packages = 0;

      shelf.rows.forEach(function (row) { packages += row.items.length; });
      count += packages;
      total += shelf.rows.length;

      if (left > 0) shelves.push({ side: bits.side, key: shelf.key, count: packages, rows: shelf.rows.slice(0, left) });

      left -= shelf.rows.length;
    });

    bits.total = total;
    write(bits.count, count);
    look().list(bits.groups, shelves, function (shelf) { return shelf.key; }, makeGroup, drawGroup);
    look().show(bits.empty, count === 0);

    if (count === 0) drawEmpty(bits);
  }

  function drawEmpty(bits) {
    var isHome = bits.side === 'home';
    var isBare = state.data[bits.side].length === 0;

    write(bits.emptyLine, isBare ? say(isHome ? 'emptyHome' : 'emptyBank') : state.find ? say('noMatch') : say('emptyShelf', say(state.filter)));
    write(bits.emptyHint, isBare ? say(isHome ? 'emptyHomeHint' : 'emptyBankHint') : '');
  }

  function makeGroup() {
    var node = el('div', 'pb-group');
    var bits = node.pbBits = { name: el('span'), count: el('em', 'pb-grow'), full: el('em', 'ex-bad'), rows: el('div') };

    return put(node, put(el('div', 'ex-h'), bits.name, bits.count, bits.full), bits.rows);
  }

  function drawGroup(node, shelf) {
    var bits = node.pbBits;

    write(bits.name, say(shelf.key === 'null' ? 'notBankable' : shelf.key));
    write(bits.count, shelf.count);
    write(bits.full, shelf.side === 'home' && isFull(sizeOf(shelf.key)) ? say('shelfFull') : '');
    look().list(bits.rows, shelf.rows, function (row) { return row.key; }, makeRow, drawRow);
  }

  function makeRow() {
    var node = el('div', 'ex-row act');
    var bits = node.pbBits = {
      pic: pic('p46'), name: el('b'), dot: el('i', 'pb-dot'), color: el('span'), look: el('span'), refund: el('span'), why: el('span', 'ex-warn'),
      count: el('b', 'pb-n'), move: el('button', 'ex-btn')
    };

    return put(node, bits.pic, put(el('div', 'ex-two pb-grow'), bits.name, put(el('small', 'pb-line'), bits.dot, bits.color, bits.look, bits.refund, bits.why)), bits.count, bits.move);
  }

  // The heading above a full shelf's packages says it is full, and the note above the bank says there is no free spot.
  // Only a reason of a package's own is worth a line on its row.
  function drawRow(node, row) {
    var bits = node.pbBits;
    var item = row.item;

    look().cls(node, 'ex-row act' + (ui.picked && ui.picked.key === row.key ? ' on' : ''));
    act(node, 'pick', row.side + ':' + row.kind);
    drawPic(bits.pic, item);
    write(bits.name, item.name);
    look().show(bits.dot, !!item.hex);

    if (item.hex && bits.dot.pbHex !== item.hex) bits.dot.style.background = bits.dot.pbHex = item.hex;

    write(bits.color, item.color || '');
    write(bits.look, item.look || '');
    write(bits.refund, refundLine(item));
    write(bits.why, row.side === 'home' && row.why && row.why !== 'full' && item.size ? say(row.why) : '');
    write(bits.count, row.items.length > 1 ? 'x' + row.items.length : '');
    drawMove(bits.move, row, row.items[0]);
  }

  function refundLine(item) {
    return item.refund == null ? say('noRefund') : say('refundFor', money(item.refund));
  }

  function money(value) {
    return '$' + (window.ExiledText ? window.ExiledText.number(value) : value);
  }

  function drawMove(node, row, item) {
    write(node, say(row.side === 'home' ? 'bank' : 'takeOut'));
    act(node, row.side === 'home' ? 'store' : 'takeout', idOf(item));
    look().off(node, !!row.why);
  }

  // The row the details are about: the one picked, on the other side if it has moved there, else the first there is.
  function findPicked() {
    var home = ui.home.groups.pbShelves;
    var bank = ui.bank.groups.pbShelves;
    var pick = state.pick;

    return pick && (rowOf(pick.side === 'home' ? home : bank, pick.kind) || rowOf(pick.side === 'home' ? bank : home, pick.kind)) || rowOf(home, null) || rowOf(bank, null);
  }

  function rowOf(shelves, kind) {
    for (var i = 0; i < shelves.length; i++) {
      for (var j = 0; j < shelves[i].rows.length; j++) {
        if (kind == null || shelves[i].rows[j].kind === kind) return shelves[i].rows[j];
      }
    }

    return null;
  }

  function drawDetails() {
    var bits = ui.det;
    var row = ui.picked;

    look().show(bits.none, !row);
    [bits.top, bits.des, bits.facts, bits.acts].forEach(function (node) { look().show(node, !!row); });
    look().show(bits.why, !!row && !!row.why);

    if (!row) return;

    var item = row.item;
    var kind = state.data.kinds && state.data.kinds[item.cfg] || {};
    var isHome = row.side === 'home';

    drawPic(bits.pic, item);
    write(bits.name, item.name);
    write(bits.shelf, say(item.size || 'notBankable'));
    write(bits.des, kind.des || '');
    write(bits.why, row.why ? say(row.why) : '');
    drawMove(bits.one, row, row.items[0]);
    write(bits.all, say(isHome ? 'bankAll' : 'takeAll'));
    act(bits.all, 'group', row.side);
    look().show(bits.all, row.items.length > 1);
    look().off(bits.all, !!row.why);
    look().list(bits.facts, factsOf(row, kind), function (fact) { return fact[0]; }, makeFact, drawFact);
  }

  // [word, value, shade]
  function factsOf(row, kind) {
    var item = row.item;
    var other = row.side === 'home' ? 'bank' : 'home';
    var here = countOf(row.side, item.cfg);
    var there = countOf(other, item.cfg);

    return [
      ['inYard', row.side === 'home' ? here : there],
      ['inBankTitle', row.side === 'home' ? there : here],
      ['refund', item.refund == null ? say('noRefund') : money(item.refund)],
      kind.spot ? ['spot', kind.spot] : null,
      kind.power ? ['power', say('perTick', kind.power)] : null,
      kind.cells ? ['storage', say('slots', kind.cells)] : null,
      item.color ? ['color', item.color, item.hex] : null,
      item.look ? ['look', item.look] : null
    ].filter(Boolean);
  }

  function countOf(side, cfg) {
    return state.data[side].filter(function (item) { return item.cfg === cfg; }).length;
  }

  function makeFact() {
    var node = el('div', 'pb-fact');

    node.pbBits = { name: el('span'), dot: el('i', 'pb-dot'), value: el('b') };

    return put(node, node.pbBits.name, node.pbBits.value, node.pbBits.dot);
  }

  function drawFact(node, fact) {
    var bits = node.pbBits;

    write(bits.name, say(fact[0]));
    write(bits.value, fact[1]);
    look().show(bits.dot, !!fact[2]);

    if (fact[2] && bits.dot.pbHex !== fact[2]) bits.dot.style.background = bits.dot.pbHex = fact[2];
  }

  function open(data) {
    build();
    state.data = data || state.data;
    state.isOpen = true;
    state.filter = null;
    state.find = '';
    state.pick = null;
    ui.find.value = '';
    look().text(ui.status, '');
    restart();
    ui.root.style.display = '';
  }

  function setData(data) {
    state.data = data || state.data;

    if (state.isOpen) render();
  }

  function close() {
    state.isOpen = false;

    if (!ui) return;

    ui.find.blur();
    ui.root.style.display = 'none';
  }

  function status(text) {
    build();
    clearBusy();

    // With the window closed the plugin shows the line as an Exiled's Toolkit toast instead.
    if (state.isOpen) write(ui.status, text);
  }

  // Whether the player is at home in a loaded game: the HUD button is only shown then.
  function live(isLive) {
    state.isLive = !!isLive;
    showHudButton();
  }

  // The panel's view while the build shop or the click menu is open, null otherwise; the shop's buttons and bank rows,
  // and the menu's Bank and Pack up entries, are drawn from it.
  function shop(data) {
    state.shop = data && data.shop ? data : null;
    state.menu = data && data.menu ? data.menu : null;
    state.pack = data && data.pack ? data.pack : null;
    shopVersion++;
    refreshPages();
  }

  // Runs once the Toolkit's page API is there. The HUD is CoreUI0 in the countdown before the disaster and CoreUI1 after
  // it; the Toolkit draws the button in each one's own markup and puts it back whenever the game draws the column again.
  // The shop redraws its list on every Buy and Refund and the click menu its entries every time it opens, so both are
  // handed over at every check; each patch returns at once when what it added is still there and nothing it is drawn
  // from changed.
  function startWithToolkit(api) {
    etk = api;

    if (ui) dressWindow();

    hudButton = etk.addHudButton({
      id: HUD_CLASS, order: DOCK_ORDER, icon: BOX_PATH, title: say('title'), tip: say('tip'), shown: state.isLive,
      pages: /CoreUI[01]\.html/,
      onClick: function () { send('toggle'); },
      onPlace: noteHudPlaced
    });
    shopWatch = etk.watchPages(/BuildShop\.html/, patchShop, { everyCheck: true });
    menuWatch = etk.watchPages(/SelectMenu\.html/, patchMenu, { everyCheck: true });
    watchForFrames();
    send('ready');
  }

  // Shown only at home in a loaded game, in the words the plugin sent last.
  function showHudButton() {
    if (hudButton) hudButton.update({ shown: state.isLive, title: say('title'), tip: say('tip') });
  }

  function noteHudPlaced() {
    if (!hasReportedHudPlaced) send('diag|HUD button placed in the tool column');
    hasReportedHudPlaced = true;
  }

  // What the shop and the click menu are drawn from changed: patch them now rather than at the next check.
  function refreshPages() {
    if (shopWatch) shopWatch.refresh();
    if (menuWatch) menuWatch.refresh();
  }

  // Shown while the game's click menu is open on a yard package the bank lists (Bank) or on a placed piece of furniture
  // the player can move (Pack up), last in its main column. Greyed with the reason in the menu's own hover tip when the
  // plugin would refuse it. The press names nothing: the plugin acts on whatever the menu is open on at that moment.
  // With the menu on neither (most of the time) this searches nothing: the entry placed is kept on the page's document.
  function patchMenu(doc) {
    watchMenu(doc);

    var item = menuItem();
    var existing = doc.pbMenuEntry && doc.pbMenuEntry.isConnected ? doc.pbMenuEntry : null;

    if (item === null) {
      if (existing) existing.remove();

      return;
    }

    var container = doc.getElementById('menu-container');
    var hasGameEntries = container != null && container.querySelectorAll('.menu-btn').length > (existing ? 1 : 0);

    if (!hasGameEntries) {
      if (existing) existing.remove();

      return;
    }

    if (existing && existing.getAttribute('data-key') === item.key) return;
    if (existing) existing.remove();

    doc.pbMenuEntry = menuEntry(doc, item);
    (container.querySelector('.menu-col') || container).appendChild(doc.pbMenuEntry);
  }

  // What the click menu's own entry says and does, or null when the menu is on nothing the bank works on. The key
  // changes with anything drawn, so an unchanged entry is left alone.
  function menuItem() {
    var item = state.menu ? bankItem(state.menu) : state.pack ? packItem(state.pack) : null;

    if (item) item.key = [item.action, item.isLocked].concat(item.tips).join('|');

    return item;
  }

  function bankItem(menu) {
    var why = menu.why || '';

    return { cls: MENU_CLASS, label: say('bank'), tips: why ? [say(why)] : [], isLocked: !!why, action: 'menubank' };
  }

  // A blocked piece shows the game's reason. A story piece warns either way, as packing it is allowed. The warning is a
  // separate part of the tooltip, since the reason may or may not end with a period.
  function packItem(pack) {
    var tip = pack.why === 'blocked' ? pack.reason || '' : pack.why ? say(pack.why) : pack.intoBank ? say('packToBank') : '';
    var tips = (tip ? [tip] : []).concat(pack.story ? [say('storyWarn')] : []);

    return { cls: PACK_CLASS, label: say('packUp'), tips: tips, isLocked: !!pack.why, action: 'menupack' };
  }

  // The menu draws its entries a moment after it opens; adding the Bank entry the moment they appear, rather than at
  // the next poll, keeps it from showing up late, after the player has already moved to click.
  function watchMenu(doc) {
    if (doc.pbMenuWatched || !doc.body || typeof MutationObserver === 'undefined') return;

    doc.pbMenuWatched = true;
    new MutationObserver(function () {
      try {
        patchMenu(doc);
      } catch (e) {}
    }).observe(doc.body, { childList: true, subtree: true });
  }

  // Built like the game's menu tooltips: one tip-text per part, with a tip-divider between them.
  function tooltip(doc, tips) {
    var node = make(doc, 'div', 'menu-btn-tooltip');

    tips.forEach(function (tip) {
      if (node.firstChild) node.appendChild(make(doc, 'div', 'tip-divider'));

      node.appendChild(make(doc, 'div', 'tip-text', tip));
    });

    return node;
  }

  function menuEntry(doc, item) {
    var node = make(doc, 'div', 'menu-btn show ' + item.cls + (item.isLocked ? ' locked' : ''));
    var svg = boxIcon(doc, 'menu-btn-icon');

    node.setAttribute('data-interactive', '');
    node.setAttribute('data-key', item.key);
    svg.setAttribute('fill', 'currentColor');
    node.appendChild(svg);
    node.appendChild(make(doc, 'span', 'menu-btn-text', item.label));

    if (item.tips.length) node.appendChild(tooltip(doc, item.tips));

    node.addEventListener('click', function (e) {
      e.stopPropagation();

      if (!item.isLocked) sendAction(item.action);
    });

    return node;
  }

  function boxIcon(doc, className) {
    return svgIcon(doc, className, BOX_PATH);
  }

  function svgIcon(doc, className, shape) {
    var svg = doc.createElementNS(SVG_NS, 'svg');
    var path = doc.createElementNS(SVG_NS, 'path');

    if (className) svg.setAttribute('class', className);

    svg.setAttribute('viewBox', '0 0 24 24');
    path.setAttribute('d', shape);
    svg.appendChild(path);

    return svg;
  }

  // Buttons in the shop's own look (its Refund button), plus the bank rows, which copy its package rows.
  var SHOP_CSS = [
    '.pb-bank-btn{margin-left:6px}',
    '.pb-bank-btn:disabled{opacity:.35;cursor:default}',
    '.pb-bank-btn:disabled:hover{color:inherit;border-color:inherit}',
    '#pb-shop-bank{margin-top:10px;padding-top:8px;border-top:1px solid rgba(251,176,52,.35)}',
    '.pb-shop-title{font-size:13px;color:#fbb034;margin:0 0 6px 2px}',
    '.pb-shop-row{display:flex;align-items:center;background-color:rgba(48,48,51,.35);padding:8px 15px;margin-bottom:4px;border-radius:4px;border:1px dashed rgba(251,176,52,.3)}',
    '.pb-shop-icon{width:36px;height:36px;margin-right:15px;display:flex;align-items:center;justify-content:center;color:#aaa}',
    '.pb-shop-icon img{width:100%;height:100%;object-fit:contain}',
    '.pb-shop-name{flex:1;font-size:14px;color:#c8c8c8}',
    '.pb-shop-why{font-size:11px;color:#999;margin-right:8px}'
  ].join('\n');

  // While the shop's view is here, every game row the bank can take gets a Bank button beside its Refund button, and
  // the banked packages are listed under the rows. Rows are matched by their place in the list, which is the index the
  // shop itself refunds by. Without the view everything the bank added comes back out.
  //
  // What was done is kept on the page's document (doc.pbShop): the view's version, the rows as they were, the button put
  // in each, and the bank section. A check that finds all of it unchanged returns without searching the page.
  function patchShop(doc) {
    var data = state.shop;

    if (!data || !doc.body) {
      unpatchShop(doc);

      return;
    }

    if (isShopPatched(doc)) return;

    var rows = doc.querySelectorAll('.package-item');
    var section = doc.getElementById(SHOP_BANK_ID);
    var buttons = [];

    addShopStyle(doc);
    rows.forEach(function (row, index) { buttons.push(patchShopRow(doc, row, rowFor(data, index))); });
    doc.pbShopRows = doc.pbShopRows || doc.getElementsByClassName('package-item');
    doc.pbShop = { version: shopVersion, rows: Array.prototype.slice.call(rows), buttons: buttons, section: placeShopBank(doc, section, rows) };

    if (!hasReportedShopPatched) send('diag|bank added to the build shop');
    hasReportedShopPatched = true;
  }

  // Nothing to take out of a shop page the bank never added to.
  function unpatchShop(doc) {
    if (!doc.pbShop) return;

    doc.pbShop = null;
    removeAll(doc.querySelectorAll('.' + SHOP_BUTTON_CLASS));

    var section = doc.getElementById(SHOP_BANK_ID);

    if (section) section.remove();
  }

  // The same view, the same rows in the same order, each button still in its row, and the bank section still last
  // under the rows.
  function isShopPatched(doc) {
    var done = doc.pbShop;
    var rows = doc.pbShopRows;

    if (!done || done.version !== shopVersion || !done.section || !done.section.isConnected) return false;
    if (rows.length !== done.rows.length) return false;

    for (var i = 0; i < rows.length; i++) {
      if (rows.item(i) !== done.rows[i]) return false;
      if (done.buttons[i] && done.buttons[i].parentNode !== done.rows[i]) return false;
    }

    var list = done.section.parentNode;

    return (rows.length === 0 || list === done.rows[0].parentNode) && list.children[list.children.length - 1] === done.section;
  }

  function rowFor(data, index) {
    return data.shop.filter(function (row) { return row.index === index; })[0] || null;
  }

  function patchShopRow(doc, row, entry) {
    var existing = row.querySelector('.' + SHOP_BUTTON_CLASS);

    if (!entry) {
      if (existing) existing.remove();

      return null;
    }

    var node = existing || shopBankButton(doc, row);
    node.textContent = say('bank');
    node.setAttribute('data-index', String(entry.index));
    node.disabled = !!entry.why;

    return node;
  }

  // Placed straight after the Refund button, the row's last child.
  function shopBankButton(doc, row) {
    var node = make(doc, 'button', 'return-btn ' + SHOP_BUTTON_CLASS);

    row.appendChild(node);
    node.addEventListener('mousedown', function (e) { e.stopPropagation(); });
    node.addEventListener('click', function (e) {
      e.stopPropagation();

      if (!node.disabled) sendAction('bank|' + node.getAttribute('data-index'));
    });

    return node;
  }

  // Redrawn only when the view changed, so the game's hover state on it is not reset every poll; kept after the rows,
  // which the shop adds to and takes from at the end of its list.
  function placeShopBank(doc, section, rows) {
    var list = rows.length > 0 ? rows[0].parentNode : doc.querySelector('.left-content-wrapper');

    if (!list) return null;

    if (section && section.getAttribute('data-version') === String(shopVersion)) {
      if (section.parentNode !== list || list.children[list.children.length - 1] !== section) list.appendChild(section);

      return section;
    }

    if (section) section.remove();

    return list.appendChild(shopBank(doc));
  }

  function shopBank(doc) {
    var data = state.shop;
    var section = make(doc, 'div');

    section.id = SHOP_BANK_ID;
    section.setAttribute('data-version', String(shopVersion));
    section.appendChild(make(doc, 'div', 'pb-shop-title', say('inBank', data.bank.length)));
    data.bank.forEach(function (item) { section.appendChild(shopBankRow(doc, item, data.takeWhy)); });
    section.addEventListener('mousedown', function (e) { e.stopPropagation(); });
    section.addEventListener('click', onShopClick);
    section.addEventListener('error', swapBrokenIcon, true);

    return section;
  }

  function shopBankRow(doc, item, why) {
    var row = make(doc, 'div', 'pb-shop-row');

    row.appendChild(icon(doc, item, 'pb-shop-icon'));
    row.appendChild(make(doc, 'div', 'pb-shop-name', item.name));

    if (why) row.appendChild(make(doc, 'span', 'pb-shop-why', say(why)));

    row.appendChild(button(doc, say('takeOut'), 'takeout', item.slot, !why, 'return-btn'));

    return row;
  }

  function onShopClick(e) {
    var target = e.target.closest('[data-act]');

    if (!target) return;

    e.stopPropagation();

    if (!target.disabled) sendAction(target.getAttribute('data-act') + '|' + target.getAttribute('data-args'));
  }

  function addShopStyle(doc) {
    etk.addStyle(doc, SHOP_STYLE_ID, SHOP_CSS);
  }

  function removeAll(nodes) {
    nodes.forEach(function (node) { node.remove(); });
  }

  // A game page in a new iframe is patched, and the click menu watched, as soon as the iframe appears and again when
  // it loads, not at the Toolkit's next check; the menu's Bank entry depends on that watcher being in place before the
  // game draws the menu's buttons.
  function watchForFrames() {
    if (typeof MutationObserver === 'undefined') return;

    // Any change in the root (the bank's own panel included) lands here, so the check walks the browser's kept list of
    // iframes and searches nothing.
    new MutationObserver(function () {
      var frames = document.getElementsByTagName('iframe');
      var isNew = false;

      for (var i = 0; i < frames.length; i++) {
        var frame = frames[i];

        if (frame.pbLoadWatched) continue;

        frame.pbLoadWatched = true;
        frame.addEventListener('load', refreshPages);
        isNew = true;
      }

      if (isNew) refreshPages();
    }).observe(document.body, { childList: true, subtree: true });
  }

  window.__slpkgbank = { open: open, setData: setData, close: close, status: status, live: live, shop: shop };
  withToolkit(startWithToolkit);
})();
