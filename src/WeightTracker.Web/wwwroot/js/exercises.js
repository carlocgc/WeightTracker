// Filters the exercises inside each [data-exercise-filter] by the words typed and the muscle group chosen.
document.querySelectorAll('[data-exercise-filter]').forEach((root) => {
  const search = root.querySelector('[data-filter-search]');
  const chips = [...root.querySelectorAll('[data-filter-muscle]')];
  const empty = root.querySelector('[data-filter-empty]');
  // "pushup", "push up" and "push-up" should all match.
  const items = [...root.querySelectorAll('[data-filter-item]')].map((element) => {
    const words = element.dataset.filterItem.toLowerCase();
    return { element, text: `${words.replaceAll('-', ' ')} ${words.replace(/[^a-z0-9]/g, '')}` };
  });

  function filter() {
    const words = search.value.toLowerCase().replaceAll('-', ' ').split(' ').filter(Boolean);
    const muscle = chips.find((chip) => chip.ariaPressed === 'true').dataset.filterMuscle;
    let shown = 0;
    for (const { element, text } of items) {
      element.hidden = (muscle && element.dataset.muscle !== muscle) || !words.every((word) => text.includes(word));
      shown += element.hidden ? 0 : 1;
    }
    root.querySelectorAll('[data-filter-group]').forEach((group) => {
      group.hidden = !group.querySelector('[data-filter-item]:not([hidden])');
    });
    empty.textContent = shown ? '' : 'No exercises match.';
  }

  search.addEventListener('input', filter);
  // Enter would otherwise submit the form around the picker.
  search.addEventListener('keydown', (event) => event.key === 'Enter' && event.preventDefault());
  // Typing here isn't a change to the page's form.
  root.addEventListener('change', (event) => event.stopPropagation());
  chips.forEach((chip) => chip.addEventListener('click', () => {
    chips.forEach((other) => { other.ariaPressed = String(other === chip); });
    filter();
  }));
  root.addEventListener('filter-reset', () => {
    search.value = '';
    chips.forEach((chip, index) => { chip.ariaPressed = String(index === 0); });
    filter();
  });
});

/** Returns an exercise's animation, or nothing if it can't be loaded. */
async function loadDemo(slug) {
  const url = document.querySelector('[data-exercise-picker]').dataset.demoUrl;
  try {
    const response = await fetch(`${url}&slug=${slug}`);
    // Signed out, this would be the login page.
    return response.ok && !response.redirected ? await response.text() : '';
  } catch {
    return '';
  }
}

// Loads each animation in the picker when it scrolls into view, as there are too many to load at once.
const demoObserver = new IntersectionObserver((entries) => entries.filter((entry) => entry.isIntersecting).forEach(async ({ target }) => {
  demoObserver.unobserve(target);
  target.innerHTML = await loadDemo(target.closest('[data-slug]').dataset.slug);
}), { root: document.querySelector('[data-exercise-picker]') });
document.querySelectorAll('[data-picker-demo]').forEach((demo) => demoObserver.observe(demo));

/** Opens the picker and calls onPick with the chosen exercise's data attributes. */
function pickExercise(onPick) {
  const picker = document.querySelector('[data-exercise-picker]');
  picker.dispatchEvent(new Event('filter-reset'));
  picker.onclick = (event) => {
    const choice = event.target.closest('[data-slug]');
    // A click on the dialog itself is on the backdrop.
    if (choice || event.target === picker || event.target.closest('[data-picker-close]')) {
      picker.close();
    }
    if (choice) {
      onPick(choice.dataset);
    }
  };
  picker.showModal();
  picker.scrollTop = 0;
  // On a phone the keyboard would cover the list, so only focus the search where there is a mouse.
  if (window.matchMedia('(pointer: fine)').matches) {
    picker.querySelector('[data-filter-search]').focus();
  }
}
