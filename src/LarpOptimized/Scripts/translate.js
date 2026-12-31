// Traduce el texto visible sin salir de la página: el programa pide lotes, los traduce y los devuelve.
// Solo se cambian nodos de texto: nada se interpreta como HTML y no se tocan los campos de escritura.
(() => {
  if (window.__larpTranslate) return;

  const SKIP = 'script,style,noscript,textarea,input,select,code,pre,kbd,samp,svg,math,'
    + '[translate="no"],.notranslate,[contenteditable]:not([contenteditable="false"])';
  // Los textos del mismo bloque se envían juntos para que la frase se traduzca entera.
  const BLOCK = 'p,li,td,th,h1,h2,h3,h4,h5,h6,div,section,article,aside,header,footer,nav,main,'
    + 'blockquote,dd,dt,figcaption,caption,label,button,summary,ul,ol,table,form,body';
  const done = new WeakMap(); // nodo -> texto que se le dejó puesto
  const changed = [];         // [nodo, original, traducido], para «Ver original»
  let pending = new Set();
  let batch = [];

  const wanted = node => {
    const text = node.nodeValue;
    if (!/\p{L}/u.test(text) || done.get(node) === text) return false;
    const parent = node.parentElement;
    return !!parent && !parent.closest(SKIP);
  };

  const scan = root => {
    if (root.nodeType === Node.TEXT_NODE) {
      if (wanted(root)) pending.add(root);
      return;
    }
    if (root.nodeType !== Node.ELEMENT_NODE || root.closest(SKIP)) return;

    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
    while (walker.nextNode()) if (wanted(walker.currentNode)) pending.add(walker.currentNode);
  };

  // Las páginas que cargan contenido al bajar también se traducen.
  const observer = new MutationObserver(records => {
    for (const record of records) {
      if (record.type === 'characterData') scan(record.target);
      else record.addedNodes.forEach(scan);
    }
  });
  observer.observe(document.documentElement, { childList: true, subtree: true, characterData: true });
  if (document.body) scan(document.body);

  // Primero lo que está en pantalla.
  const near = [], far = [];
  for (const node of pending) {
    const box = node.parentElement.getBoundingClientRect();
    (box.width > 0 && box.bottom > 0 && box.top < innerHeight ? near : far).push(node);
  }
  pending = new Set(near.concat(far));

  window.__larpTranslate = {
    // Siguiente lote: grupos de textos, uno por frase o párrafo; unos 2000 caracteres en total.
    next() {
      batch = [];
      let size = 0, group = null, block = null;
      for (const node of pending) {
        const owner = node.parentElement?.closest(BLOCK);
        const same = group !== null && owner === block && group.length < 20;
        if (!same && (batch.length >= 30 || size > 2000)) break;
        pending.delete(node);
        if (!node.isConnected || !wanted(node)) continue;
        if (!same) {
          group = [];
          block = owner;
          batch.push(group);
        }
        group.push([node, node.nodeValue]);
        size += node.nodeValue.length;
      }
      return batch.map(parts => parts.map(([, text]) => text.replace(/\s+/g, ' ')));
    },
    apply(translations) {
      batch.forEach((parts, i) => parts.forEach(([node, original], j) => {
        const piece = translations[i]?.[j];
        if (node.nodeValue !== original || typeof piece !== 'string') return;
        const text = original.match(/^\s*/)[0] + piece.trim() + original.match(/\s*$/)[0];
        done.set(node, text);
        node.nodeValue = text;
        changed.push([node, original, text]);
      }));
      batch = [];
    },
    restore() {
      observer.disconnect();
      for (const [node, original, text] of changed) if (node.nodeValue === text) node.nodeValue = original;
      delete window.__larpTranslate;
    },
  };
})();
