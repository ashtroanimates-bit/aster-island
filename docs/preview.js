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
