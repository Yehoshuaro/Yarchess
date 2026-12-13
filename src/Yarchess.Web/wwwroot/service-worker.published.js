// Cache-first app shell: a repeat visit loads without the network. Stockfish is cached on first use, not on install,
// so a first visit does not download the engine until a game starts.
self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall()));
self.addEventListener('activate', event => event.waitUntil(onActivate()));
self.addEventListener('fetch', event => event.respondWith(onFetch(event)));

const cachePrefix = 'yarchess-';
const cacheName = `${cachePrefix}${self.assetsManifest.version}`;
const include = [/\.wasm$/, /\.html$/, /\.js$/, /\.json$/, /\.css$/, /\.dat$/, /\.txt$/];
const exclude = [/^service-worker\.js$/, /^stockfish\//, /\.(br|gz)$/];
const engineCache = `${cachePrefix}engine-v1`;

async function onInstall() {
  const requests = self.assetsManifest.assets
    .filter(a => include.some(p => p.test(a.url)) && !exclude.some(p => p.test(a.url)))
    .map(a => new Request(a.url, { integrity: a.url.endsWith('.html') ? undefined : a.hash, cache: 'no-cache' }));
  await caches.open(cacheName).then(c => c.addAll(requests));
  self.skipWaiting();
}

async function onActivate() {
  const keys = await caches.keys();
  await Promise.all(keys.filter(k => k.startsWith(cachePrefix) && k !== cacheName && k !== engineCache).map(k => caches.delete(k)));
  await self.clients.claim();
}

async function onFetch(event) {
  const req = event.request;
  if (req.method !== 'GET') return fetch(req);
  const url = new URL(req.url);
  if (url.pathname.includes('/stockfish/')) {
    const cache = await caches.open(engineCache);
    const hit = await cache.match(req);
    if (hit) return hit;
    const res = await fetch(req);
    if (res.ok) cache.put(req, res.clone());
    return res;
  }
  const cache = await caches.open(cacheName);
  const key = req.mode === 'navigate' ? new URL('index.html', self.registration.scope).href : req;
  return (await cache.match(key)) || fetch(req);
}
