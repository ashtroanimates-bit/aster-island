const island = document.querySelector('#island');
const hint = document.querySelector('#hint');
const wall = document.querySelector('#wall');
const choices = document.querySelectorAll('.swatches button');
let open = true;
function showIsland(expanded) {
  open = expanded;
  island.setAttribute('aria-expanded', String(open));
  hint.textContent = open ? 'Click the island to collapse' : 'Hover or tap the island to expand';
}
island.addEventListener('click', () => showIsland(!open));
island.addEventListener('pointerenter', e => {
  if (e.pointerType === 'mouse' && !open) showIsland(true);
});
island.addEventListener('keydown', e => {
  if (e.key === 'Escape') showIsland(false);
});
choices.forEach(button => button.addEventListener('click', () => {
  wall.src = button.querySelector('img').src;
  wall.alt = button.title + ' desktop wallpaper';
  choices.forEach(item => item.setAttribute('aria-pressed', String(item === button)));
}));
function updateClock() {
  const now = new Date();
  document.querySelectorAll('.clock').forEach(el => {
    el.textContent = now.toLocaleTimeString('en-US', {hour:'numeric', minute:'2-digit'});
  });
  document.querySelectorAll('.date').forEach(el => {
    el.textContent = now.toLocaleDateString('en-GB', {weekday:'short', day:'numeric', month:'short'});
  });
}
updateClock();
setInterval(updateClock, 15000);

const demo = document.querySelector('#demo');
const player = demo.querySelector('video');
document.querySelector('#watch').addEventListener('click', event => {
  if (!demo.showModal) return;
  event.preventDefault();
  demo.showModal();
  player.play().catch(() => {});
});
demo.querySelector('button').addEventListener('click', () => demo.close());
demo.addEventListener('close', () => {
  player.pause();
  player.currentTime = 0;
});
const share = document.querySelector('#share');
const url = document.querySelector('link[rel=canonical]').href;
share.addEventListener('click', async () => {
  try {
    await navigator.clipboard.writeText(url);
    share.textContent = 'Link copied';
    setTimeout(() => { share.textContent = 'Copy link'; }, 2200);
  } catch {
    window.prompt('Copy this link to share Aster Island', url);
  }
});
