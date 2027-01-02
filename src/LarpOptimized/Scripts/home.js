(() => {
  // Al reescribir la página sobre sí misma, se sueltan los avisos anteriores.
  window.larp?.abort();
  const control = window.larp = new AbortController();
  // Lo que se conserva entre un repintado y otro.
  const state = window.larpEstado ??= { tab: 'widgets', sel: null, scroll: 0 };
  const on = (target, type, handler) => target.addEventListener(type, handler, { signal: control.signal });
  const key = document.querySelector('meta[name=larp]')?.content;
  const send = (op, more) => window.chrome?.webview?.postMessage({ larp: 'inicio', clave: key, op, ...more });
  const all = selector => [...document.querySelectorAll(selector)];

  // Las fotos ya recibidas se ponen en seguida, para que no parpadeen al repintar.
  for (const image of all('img[data-foto]')) {
    const data = window.larpFotos?.[image.dataset.foto];
    if (data) image.src = data;
  }

  // Reloj y fecha.
  clearInterval(window.reloj);
  const hour = document.getElementById('hora');
  if (hour) {
    const date = document.getElementById('fecha');
    const twelve = hour.dataset.doce === 'si';
    const tick = () => {
      const now = new Date();
      hour.textContent = now.toLocaleTimeString('es', { hour: 'numeric', minute: '2-digit', hour12: twelve });
      date.textContent = now.toLocaleDateString('es', { weekday: 'long', day: 'numeric', month: 'long' });
    };
    tick();
    window.reloj = setInterval(tick, 5000);
    on(document, 'visibilitychange', tick);
  }

  // Botones. Lo que se cambia lo guarda el navegador, que vuelve a pintar la página.
  on(document.body, 'click', event => {
    const button = event.target.closest('button[data-op]');
    if (!button) return;
    send(button.dataset.op, {
      id: button.dataset.id ?? button.closest('.w')?.dataset.id,
      valor: button.dataset.valor,
    });
  });

  // Las notas se guardan al dejar de escribir.
  for (const note of all('textarea[data-nota]')) {
    let wait;
    let sent = note.value;
    const save = () => {
      clearTimeout(wait);
      if (note.value === sent) return;
      sent = note.value;
      send('texto', { id: note.dataset.nota, texto: sent });
    };
    on(note, 'input', () => {
      clearTimeout(wait);
      wait = setTimeout(save, 300);
    });
    on(note, 'blur', save);
  }

  if (!document.body.classList.contains('editando')) {
    // La próxima vez el panel se abre desde el principio.
    Object.assign(state, { tab: 'widgets', sel: null, scroll: 0 });
    return;
  }

  // ----- Personalizando: mover, estirar y añadir widgets -----
  const ROW = 56, GAP = 10, COLUMNS = 12;
  const grid = document.querySelector('.rejilla');
  const panel = document.querySelector('.panel');
  const widgets = () => all('.w');
  const find = id => widgets().find(widget => widget.dataset.id === id);
  const clamp = (value, low, high) => Math.min(Math.max(value, low), high);
  const read = widget => {
    const box = { id: widget.dataset.id };
    for (const side of ['x', 'y', 'w', 'h']) box[side] = Number(widget.style.getPropertyValue('--' + side));
    return box;
  };
  const place = (element, box) => {
    for (const side of ['x', 'y', 'w', 'h']) element.style.setProperty('--' + side, box[side]);
  };
  const same = (a, b) => a.x === b.x && a.y === b.y && a.w === b.w && a.h === b.h;
  const overlap = (a, b) => a.x < b.x + b.w && b.x < a.x + a.w && a.y < b.y + b.h && b.y < a.y + a.h;

  // Igual que HomeLayout.Resolve: el que se toca se queda y los que choquen bajan.
  const resolve = (boxes, first) => {
    const placed = [];
    const rank = box => (box.id === first ? 0 : 1);
    const sorted = boxes.map(box => ({ ...box })).sort((a, b) => rank(a) - rank(b) || a.y - b.y || a.x - b.x);
    for (const box of sorted) {
      let hits;
      while ((hits = placed.filter(other => overlap(other, box))).length) {
        box.y = Math.max(...hits.map(other => other.y + other.h));
      }
      placed.push(box);
    }
    return placed;
  };

  // Coloca todos; los que cambian de sitio se deslizan.
  const show = (boxes, except) => {
    const moving = boxes.map(box => [find(box.id), box]).filter(([widget]) => widget);
    const before = moving.map(([widget]) => widget.getBoundingClientRect());
    for (const [widget, box] of moving) place(widget, box);
    moving.forEach(([widget], i) => {
      if (widget === except) return;
      const after = widget.getBoundingClientRect();
      const dx = before[i].left - after.left, dy = before[i].top - after.top;
      if (dx || dy) widget.animate([{ transform: `translate(${dx}px,${dy}px)` }, { transform: 'none' }], 140);
    });
  };

  // Siempre queda sitio debajo para soltar cosas.
  const room = () => {
    const bottom = Math.max(0, ...widgets().map(read).map(box => box.y + box.h));
    grid.style.minHeight = `${(bottom + 3) * (ROW + GAP)}px`;
  };

  const showSizes = () => {
    const widget = state.sel && find(state.sel);
    if (!widget) return;
    const box = read(widget);
    for (const output of all(`.ajuste[data-de="${state.sel}"] output`)) output.textContent = box[output.dataset.ver];
  };

  const select = id => {
    state.sel = id && find(id) ? id : null;
    for (const widget of widgets()) widget.classList.toggle('elegido', widget.dataset.id === state.sel);
    for (const sheet of all('.ajuste')) sheet.hidden = sheet.dataset.de !== state.sel;
    showSizes();
  };

  const store = id => send('disposicion', { id, items: widgets().map(read) });

  // Mover o estirar con botones y teclado.
  const change = (id, x, y, w, h) => {
    const widget = find(id);
    if (!widget) return;
    const box = read(widget);
    const next = { ...box };
    next.w = clamp(w ?? box.w, Number(widget.dataset.minw), COLUMNS);
    next.h = clamp(h ?? box.h, Number(widget.dataset.minh), 12);
    next.x = clamp(x ?? box.x, 0, COLUMNS - next.w);
    next.y = clamp(y ?? box.y, 0, 200);
    if (same(box, next)) return;
    show(resolve(widgets().map(read).map(other => (other.id === id ? next : other)), id));
    room();
    showSizes();
    store(id);
  };

  const openTab = name => {
    state.tab = name;
    for (const section of all('[data-seccion]')) section.hidden = section.dataset.seccion !== name;
    for (const button of all('[data-pestana]')) button.classList.toggle('activa', button.dataset.pestana === name);
  };

  const saveLink = sheet => send('enlace', {
    id: sheet.dataset.de,
    texto: sheet.querySelector('[data-campo=texto]').value,
    url: sheet.querySelector('[data-campo=url]').value,
  });

  on(document.body, 'click', event => {
    const tab = event.target.closest('[data-pestana]');
    if (tab) openTab(tab.dataset.pestana);

    const step = event.target.closest('[data-medida]');
    if (step && state.sel) {
      const box = read(find(state.sel));
      const by = Number(step.dataset.paso);
      if (step.dataset.medida === 'w') change(state.sel, null, null, box.w + by, null);
      else change(state.sel, null, null, null, box.h + by);
    }

    if (event.target.closest('[data-guardar]')) saveLink(event.target.closest('.ajuste'));

    // Con el teclado no hay arrastre: la ficha se añade al pulsarla.
    const tile = event.target.closest('[data-nuevo]');
    if (tile && event.detail === 0) send('poner', { tipo: tile.dataset.nuevo });
    if (event.target.closest('a')) event.preventDefault();
  });

  const color = document.getElementById('color');
  const dark = document.getElementById('oscuro');
  const paint = () => send('color', { valor: color.value, oscuro: dark.checked });
  on(color, 'change', paint);
  on(dark, 'change', paint);

  // ----- Arrastrar -----
  let drag = null;
  const metrics = () => {
    const rect = grid.getBoundingClientRect();
    return { left: rect.left, top: rect.top, stepX: (rect.width + GAP) / COLUMNS, stepY: ROW + GAP };
  };

  const slot = () => {
    const element = document.createElement('div');
    element.className = 'hueco';
    grid.append(element);
    return element;
  };

  // Enseña cómo quedaría todo si se soltara aquí.
  const preview = next => {
    const spot = `${next.x},${next.y},${next.w},${next.h}`;
    if (drag.spot === spot) return;
    drag.spot = spot;
    drag.slot ??= slot();
    place(drag.slot, next);
    const others = drag.base.filter(box => box.id !== next.id);
    show(resolve([...others, next], next.id), drag.mode === 'move' ? drag.widget : null);
  };

  const restore = () => {
    drag.spot = null;
    drag.slot?.remove();
    drag.slot = null;
    show(drag.base);
  };

  on(document, 'pointerdown', event => {
    if (event.button !== 0 || drag) return;
    const tile = event.target.closest('[data-nuevo]');
    const widget = event.target.closest('.w');
    const start = { startX: event.clientX, startY: event.clientY, active: false };
    if (tile) {
      if (tile.disabled) return;
      drag = { ...start, mode: 'new', tile, base: widgets().map(read) };
    } else if (widget && !event.target.closest('button')) {
      select(widget.dataset.id);
      const rect = widget.getBoundingClientRect();
      const mode = event.target.closest('.estirar') ? 'size' : 'move';
      drag = { ...start, mode, widget, dx: event.clientX - rect.left, dy: event.clientY - rect.top, base: widgets().map(read) };
    } else {
      if (!event.target.closest('.panel, button')) select(null);
      return;
    }
    event.preventDefault();
  });

  on(window, 'pointermove', event => {
    if (!drag) return;
    const px = event.clientX, py = event.clientY;
    if (!drag.active) {
      if (Math.hypot(px - drag.startX, py - drag.startY) < 5) return;
      drag.active = true;
      if (drag.mode === 'new') {
        drag.ghost = drag.tile.cloneNode(true);
        drag.ghost.className = 'fantasma';
        delete drag.ghost.dataset.nuevo;
        document.body.append(drag.ghost);
      } else {
        drag.widget.classList.add('arrastrado');
      }
    }

    // Cerca del borde, la página se desplaza.
    if (py > innerHeight - 30) scrollBy(0, 14);
    else if (py < 30) scrollBy(0, -14);

    const m = metrics();
    if (drag.mode === 'new') {
      drag.ghost.style.left = `${px - 55}px`;
      drag.ghost.style.top = `${py - 30}px`;
      const area = panel.getBoundingClientRect();
      if (px >= area.left && py >= area.top) {
        drag.at = null;
        restore();
        return;
      }
      const w = Number(drag.tile.dataset.w), h = Number(drag.tile.dataset.h);
      const x = clamp(Math.round((px - m.left) / m.stepX - w / 2), 0, COLUMNS - w);
      const y = clamp(Math.floor((py - m.top) / m.stepY), 0, 200);
      drag.at = { x, y };
      preview({ id: '', x, y, w, h });
      return;
    }

    const own = drag.base.find(box => box.id === drag.widget.dataset.id);
    if (drag.mode === 'move') {
      const x = clamp(Math.round((px - drag.dx - m.left) / m.stepX), 0, COLUMNS - own.w);
      const y = clamp(Math.round((py - drag.dy - m.top) / m.stepY), 0, 200);
      drag.widget.style.transform = '';
      preview({ ...own, x, y });
      // El widget sigue al puntero; el hueco enseña dónde quedará.
      const moveX = px - drag.dx - (m.left + x * m.stepX);
      const moveY = py - drag.dy - (m.top + y * m.stepY);
      drag.widget.style.transform = `translate(${moveX}px,${moveY}px)`;
    } else {
      const w = clamp(Math.round((px - m.left - own.x * m.stepX + GAP) / m.stepX), Number(drag.widget.dataset.minw), COLUMNS - own.x);
      const h = clamp(Math.round((py - m.top - own.y * m.stepY + GAP) / m.stepY), Number(drag.widget.dataset.minh), 12);
      preview({ ...own, w, h });
      showSizes();
    }
  });

  const finish = cancel => {
    if (!drag) return;
    if (cancel && drag.active) restore();
    const done = drag;
    drag = null;
    done.slot?.remove();
    done.ghost?.remove();
    if (done.widget) {
      done.widget.classList.remove('arrastrado');
      done.widget.style.transform = '';
    }
    if (cancel) return;

    if (done.mode === 'new') {
      // Un clic lo añade donde haya hueco; arrastrado, donde se suelte.
      if (!done.active) send('poner', { tipo: done.tile.dataset.nuevo });
      else if (done.at) send('poner', { tipo: done.tile.dataset.nuevo, ...done.at });
      return;
    }

    room();
    showSizes();
    const changed = done.base.some(box => !same(box, read(find(box.id))));
    if (changed) store(done.widget.dataset.id);
  };
  on(window, 'pointerup', () => finish(false));
  on(window, 'pointercancel', () => finish(true));
  on(document, 'dragstart', event => event.preventDefault());

  on(document, 'keydown', event => {
    if (event.key === 'Enter' && event.target.matches('[data-campo]')) {
      saveLink(event.target.closest('.ajuste'));
      return;
    }
    if (event.target.matches('input, textarea')) return;
    if (event.key === 'Escape') {
      event.preventDefault();
      if (drag) finish(true);
      else send('organizar');
      return;
    }
    if (!state.sel) return;
    if (event.key === 'Delete') {
      send('quitar', { id: state.sel });
      return;
    }
    const step = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }[event.key];
    if (!step) return;
    event.preventDefault();
    const box = read(find(state.sel));
    if (event.shiftKey) change(state.sel, null, null, box.w + step[0], box.h + step[1]);
    else change(state.sel, box.x + step[0], box.y + step[1]);
  });

  // Estado al abrir o repintar. Lo recién añadido llega elegido y a la vista.
  const added = document.body.dataset.sel;
  openTab(state.tab);
  room();
  select(added ?? state.sel);
  panel.scrollTop = added ? 0 : state.scroll;
  on(panel, 'scroll', () => { state.scroll = panel.scrollTop; });
  if (added) setTimeout(() => find(added)?.scrollIntoView({ block: 'nearest' }));
})();
