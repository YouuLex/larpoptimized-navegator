(() => {
  // Al reescribir la página sobre sí misma, se sueltan los avisos anteriores.
  window.larp?.abort();
  const control = window.larp = new AbortController();
  const on = (target, type, handler) => target.addEventListener(type, handler, { signal: control.signal });
  const send = (op, more) => window.chrome?.webview?.postMessage({ larp: 'inicio', op, ...more });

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

  // Botones de organizar. Lo que se cambia lo guarda el navegador, que vuelve a pintar la página.
  on(document.body, 'click', event => {
    const button = event.target.closest('button[data-op]');
    if (!button) return;
    send(button.dataset.op, {
      id: button.dataset.id ?? button.closest('.bloque')?.dataset.id,
      paso: Number(button.dataset.paso) || 0,
    });
  });

  // La nota se guarda al dejar de escribir.
  const note = document.getElementById('nota');
  if (note) {
    let wait;
    let sent = note.value;
    const save = () => {
      clearTimeout(wait);
      if (note.value === sent) return;
      sent = note.value;
      send('nota', { texto: sent });
    };
    on(note, 'input', () => {
      clearTimeout(wait);
      wait = setTimeout(save, 300);
    });
    on(note, 'blur', save);
  }

  // Arrastrar los bloques mientras se organiza.
  const grid = document.querySelector('.rejilla');
  if (!grid || !document.body.classList.contains('editando')) return;

  const order = () => [...grid.children].map(block => block.dataset.id);
  let dragged = null;
  let last = null;
  let before = '';

  on(grid, 'pointerdown', event => {
    if (event.button !== 0 || event.target.closest('button')) return;
    dragged = event.target.closest('.bloque');
    if (!dragged) return;
    event.preventDefault();
    before = order().join();
    grid.setPointerCapture(event.pointerId);
    dragged.classList.add('arrastrado');
  });

  on(grid, 'pointermove', event => {
    if (!dragged) return;
    const over = document.elementFromPoint(event.clientX, event.clientY)?.closest('.bloque') ?? null;
    if (over === last) return; // Así no van y vienen mientras el puntero sigue encima.
    last = over;
    if (!over || over === dragged) return;
    const blocks = [...grid.children];
    grid.insertBefore(dragged, blocks.indexOf(dragged) < blocks.indexOf(over) ? over.nextSibling : over);
  });

  const drop = () => {
    if (!dragged) return;
    dragged.classList.remove('arrastrado');
    dragged = last = null;
    if (order().join() !== before) send('orden', { ids: order() });
  };
  on(grid, 'pointerup', drop);
  on(grid, 'pointercancel', drop);
})();
