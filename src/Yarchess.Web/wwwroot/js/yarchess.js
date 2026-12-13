// Board (chessground, GPL-3.0) + Stockfish WASM worker + storage helpers.
import { Chessground } from '../lib/chessground/chessground.min.js';

let cg = null, worker = null, ready = null, queue = Promise.resolve();

export function initBoard(el, dotnet) {
  cg = Chessground(el, {
    coordinates: true,
    animation: { enabled: true, duration: 220 },
    highlight: { lastMove: true, check: true },
    movable: { free: false, showDests: true, color: 'white', dests: new Map() },
    premovable: { enabled: true, showDests: true, castle: true },
    drawable: { enabled: true },
    events: { move: (orig, dest) => dotnet.invokeMethodAsync('OnUserMove', orig, dest) },
  });
}

export function setBoard(json) {
  const s = JSON.parse(json);
  cg.set({
    fen: s.fen.split(' ')[0],
    orientation: s.orientation,
    turnColor: s.turnColor,
    lastMove: s.lastMove && s.lastMove.length === 2 ? s.lastMove : undefined,
    check: s.check,
    movable: { color: s.movableColor, dests: new Map(Object.entries(s.dests || {})) },
  });
  if (!s.lastMove) cg.set({ lastMove: undefined });
  if (s.playPremove) setTimeout(() => cg.playPremove(), 0);
}

export function cancelPremove() { if (cg) cg.cancelPremove(); }

function engine() {
  if (!ready) {
    ready = new Promise((resolve, reject) => {
      try {
        worker = new Worker(new URL('../stockfish/stockfish-19-lite-single.js', import.meta.url));
      } catch (e) { reject(e); return; }
      worker.onerror = e => reject(new Error('Stockfish не загрузился: ' + (e.message || 'нет файла stockfish/')));
      worker.onmessage = e => { if (e.data === 'readyok') resolve(); };
      worker.postMessage('uci');
      worker.postMessage('setoption name Threads value 1');
      worker.postMessage('setoption name Hash value 32');
      worker.postMessage('isready');
    });
  }
  return ready;
}

export function prefetchEngine() { engine().catch(() => { }); }

export function analyse(fen, multipv, depth, movetime) {
  const job = queue.then(() => engine()).then(() => new Promise(resolve => {
    const lines = [];
    worker.onmessage = e => {
      const l = e.data;
      if (typeof l !== 'string') return;
      if (l.startsWith('info') && l.includes(' pv ')) lines.push(l);
      else if (l.startsWith('bestmove')) resolve(lines.join('\n'));
    };
    worker.postMessage('setoption name MultiPV value ' + multipv);
    worker.postMessage('position fen ' + fen);
    worker.postMessage(movetime > 0 ? `go depth ${depth} movetime ${movetime}` : 'go depth ' + depth);
  }));
  queue = job.catch(() => {});
  return job;
}

export function newGame() {
  if (!ready) return Promise.resolve(); // a fresh worker needs no reset
  return ready.then(() => new Promise(resolve => {
    worker.onmessage = e => { if (e.data === 'readyok') resolve(); };
    worker.postMessage('ucinewgame');
    worker.postMessage('isready');
  }));
}

export function load(key) { try { return localStorage.getItem(key); } catch { return null; } }
export function save(key, value) { try { localStorage.setItem(key, value); } catch { } }

export function download(name, text, mime) {
  const a = document.createElement('a');
  a.href = URL.createObjectURL(new Blob([text], { type: mime || 'text/plain' }));
  a.download = name;
  document.body.appendChild(a); a.click(); a.remove();
  setTimeout(() => URL.revokeObjectURL(a.href), 1000);
}

export function copy(text) { return navigator.clipboard ? navigator.clipboard.writeText(text) : Promise.resolve(); }
export function scrollMoves(el) { if (el) el.scrollTop = el.scrollHeight; }
