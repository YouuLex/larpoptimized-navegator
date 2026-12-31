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

  // Signos y espacios sueltos: se envían para que la frase vaya completa, pero no se cambian.
  const isFiller = text => /^[\s,.;:!?()\[\]"'’“”–—-]*$/.test(text);

  const wanted = node => {
    const text = node.nodeValue;
    if (!text || done.get(node) === text) return false;
    const parent = node.parentElement;
    if (!parent || parent.closest(SKIP)) return false;
    // Las notas al pie («[1]») no forman parte de la frase.
    const note = parent.closest('sup');
    return !note || !note.textContent.trim().startsWith('[');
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

  // Primero lo que está en pantalla. Se mide el bloque entero para no partir una frase.
  const near = [], far = [];
  for (const node of pending) {
    const box = (node.parentElement.closest(BLOCK) ?? node.parentElement).getBoundingClientRect();
    (box.width > 0 && box.bottom > 0 && box.top < innerHeight ? near : far).push(node);
  }
  pending = new Set(near.concat(far));

  window.__larpTranslate = {
    // Siguiente lote: grupos de textos, uno por frase o párrafo; unos 2000 caracteres en total.
    next() {
      batch = [];
      let size = 0, group = [], block = null;
      // Un grupo sin ninguna letra no hace falta enviarlo.
      const close = () => {
        if (group.some(([, text]) => /\p{L}/u.test(text))) batch.push(group);
        group = [];
      };
      for (const node of pending) {
        const owner = node.parentElement?.closest(BLOCK);
        if (owner !== block || group.length >= 100) {
          close();
          if (batch.length > 0 && (batch.length >= 30 || size > 2000)) break;
          block = owner;
        }
        pending.delete(node);
        if (!node.isConnected || !wanted(node)) continue;
        const sent = node.nodeValue.replace(/\s+/g, ' ');
        group.push([node, node.nodeValue, sent]);
        size += sent.trim().length;
      }
      close();
      return batch.map(parts => parts.map(([, , sent]) => sent));
    },
    apply(translations) {
      batch.forEach((parts, i) => {
        const texts = parts.map(([, original], j) =>
          isFiller(original) ? null : translations[i]?.[j]?.trim());

        // Si el traductor repitió un signo que la página ya tiene aparte, se quita el repetido.
        parts.forEach(([, original], j) => {
          const sign = texts[j] === null && original.match(/[,.;:]/)?.[0];
          if (!sign) return;
          let k = j - 1;
          while (k >= 0 && !texts[k]) k--;
          if (k >= 0 && texts[k].endsWith(sign) && !parts[k][1].trimEnd().endsWith(sign)) {
            texts[k] = texts[k].slice(0, -1).trimEnd();
          }
        });

        parts.forEach(([node, original], j) => {
          if (node.nodeValue !== original) return;
          if (texts[j] === null) done.set(node, original);
          if (typeof texts[j] !== 'string') return;
          const text = original.match(/^\s*/)[0] + texts[j] + original.match(/\s*$/)[0];
          done.set(node, text);
          node.nodeValue = text;
          changed.push([node, original, text]);
        });
      });
      batch = [];
    },
    restore() {
      observer.disconnect();
      for (const [node, original, text] of changed) if (node.nodeValue === text) node.nodeValue = original;
      delete window.__larpTranslate;
    },
  };
})();
