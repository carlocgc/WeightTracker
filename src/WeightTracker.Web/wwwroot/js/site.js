// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// SVG animations ignore the reduced-motion setting, so pause them here.
if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
  document.querySelectorAll('.exercise-animation').forEach((svg) => svg.pauseAnimations());
}

// Set data-confirm on a form, or on one of its buttons, to ask before submitting.
document.addEventListener('submit', (event) => {
  const message = event.submitter?.dataset.confirm ?? event.target.dataset.confirm;
  if (message && !confirm(message)) {
    event.preventDefault();
  }
});

// Stops a double click creating or changing something twice.
document.querySelectorAll('form[data-submit-once]').forEach((form) => {
  let submitted = false;
  form.addEventListener('submit', (event) => {
    if (submitted) {
      event.preventDefault();
    }
    submitted = true;
  });
  // Coming back with the browser's Back button can revive this page as it was.
  window.addEventListener('pageshow', () => { submitted = false; });
});
