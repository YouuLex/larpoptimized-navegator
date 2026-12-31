// YouTube sirve los anuncios desde sus propios dominios: bloquear peticiones no basta.
// Se quitan de los datos que recibe el reproductor y, si alguno se cuela, se adelanta.
(() => {
  if (!/(^|\.)youtube(-nocookie)?\.com$/.test(location.hostname) || window.__larpYouTube) return;
  window.__larpYouTube = true;

  const AD_KEYS = ['adPlacements', 'adSlots', 'playerAds', 'adBreakHeartbeatParams'];
  const clean = target => {
    if (!target || typeof target !== 'object') return;
    for (const key of AD_KEYS) if (key in target) delete target[key];
    const inner = target.playerResponse;
    if (inner && typeof inner === 'object') for (const key of AD_KEYS) delete inner[key];
  };
  const prune = data => {
    if (Array.isArray(data)) data.forEach(clean);
    else clean(data);
    return data;
  };

  const parse = JSON.parse;
  JSON.parse = function () { return prune(parse.apply(this, arguments)); };
  const json = Response.prototype.json;
  Response.prototype.json = function () { return json.apply(this, arguments).then(prune); };

  // En la primera carga los datos del reproductor vienen escritos dentro de la página.
  let initial;
  Object.defineProperty(window, 'ytInitialPlayerResponse', {
    configurable: true,
    enumerable: true,
    get: () => initial,
    set: value => { initial = prune(value); },
  });

  // Reserva: si aun así empieza un anuncio, se silencia, se lleva al final y se pulsa «Saltar».
  let muted = null; // Cómo estaba el sonido antes del anuncio.
  setInterval(() => {
    const player = document.querySelector('.html5-video-player');
    const video = player?.querySelector('video');
    if (!video) return;

    if (!player.classList.contains('ad-showing')) {
      if (muted !== null) video.muted = muted;
      muted = null;
      return;
    }

    if (muted === null) muted = video.muted;
    video.muted = true;
    if (Number.isFinite(video.duration) && video.duration > 0) video.currentTime = video.duration;
    player.querySelector('.ytp-skip-ad-button,.ytp-ad-skip-button,.ytp-ad-skip-button-modern')?.click();
  }, 500);
})();
