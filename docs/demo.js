const examples = document.querySelector('.examples');
const source = document.querySelector('#source');
const target = document.querySelector('#target');
examples.hidden = false;
for (const button of examples.children) {
  button.addEventListener('click', () => {
    for (const option of examples.children) option.setAttribute('aria-pressed', String(option === button));
    source.textContent = button.dataset.in;
    target.lang = button.dataset.out === 'hello' ? 'en' : 'ru';
    target.textContent = button.dataset.out;
    if (!matchMedia('(prefers-reduced-motion: reduce)').matches && target.animate) {
      target.animate([{opacity: 0, transform:'translateY(6px)'}, {opacity:1,transform:'none'}], {duration:220});
    }
  });
}
