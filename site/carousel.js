(() => {
  const car = document.querySelector('.carousel');
  if (!car) return;
  const slides = car.querySelector('.slides');
  const items = [...slides.children];
  const prev = car.querySelector('.car-prev');
  const next = car.querySelector('.car-next');
  const dotsWrap = car.querySelector('.car-dots');
  const count = car.querySelector('.car-count');

  const dots = items.map((_, i) => {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'car-dot';
    btn.setAttribute('role', 'tab');
    btn.setAttribute('aria-label', `Screenshot ${i + 1} of ${items.length}`);
    btn.addEventListener('click', () => go(i));
    dotsWrap?.appendChild(btn);
    return btn;
  });

  const index = () => slides.clientWidth ? Math.round(slides.scrollLeft / slides.clientWidth) : 0;
  let target = 0;

  const go = i => {
    target = Math.max(0, Math.min(i, items.length - 1));
    slides.scrollTo({
      left: target * slides.clientWidth,
      behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth'
    });
  };

  const sync = () => {
    const i = index();
    prev.disabled = i <= 0;
    next.disabled = i >= items.length - 1;
    items.forEach((s, n) => s.toggleAttribute('inert', n !== i));
    dots.forEach((d, n) => d.setAttribute('aria-selected', n === i ? 'true' : 'false'));
    if (count) count.textContent = `${i + 1} / ${items.length}`;
  };

  prev.addEventListener('click', () => go(target - 1));
  next.addEventListener('click', () => go(target + 1));
  car.addEventListener('keydown', e => {
    if (e.target.closest('picture') && e.key !== 'ArrowLeft' && e.key !== 'ArrowRight') return;
    if (e.key === 'ArrowLeft') { e.preventDefault(); go(target - 1); }
    else if (e.key === 'ArrowRight') { e.preventDefault(); go(target + 1); }
  });
  slides.addEventListener('scroll', () => requestAnimationFrame(sync), { passive: true });
  slides.addEventListener('scrollend', () => { target = index(); sync(); });
  slides.addEventListener('pointerdown', () => { target = index(); });
  window.addEventListener('resize', () => { slides.scrollLeft = target * slides.clientWidth; sync(); });
  sync();
})();
