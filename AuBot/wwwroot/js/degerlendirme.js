(() => {
  'use strict';

  const PUAN_METINLERI = {
    1: '1 / 5 – Çok Kötü',
    2: '2 / 5 – Kötü',
    3: '3 / 5 – Orta',
    4: '4 / 5 – İyi',
    5: '5 / 5 – Çok İyi'
  };

  const supportsUserInvalid = typeof CSS !== 'undefined' && CSS.supports('selector(:user-invalid)');
  const dirtyState = new WeakMap();
  const flagged = new WeakSet();
  const announced = new WeakSet();

  const linkError = (el, shown) => {
    const errorId = el.dataset.error;
    if (!errorId) return;
    const ids = (el.getAttribute('aria-describedby') || '')
      .split(/\s+/)
      .filter((id) => id && id !== errorId);
    if (shown) ids.push(errorId);
    if (ids.length) el.setAttribute('aria-describedby', ids.join(' '));
    else el.removeAttribute('aria-describedby');
  };

  let announcer;
  let announceTimer;
  let announcedField;

  const ensureAnnouncer = () => {
    if (announcer) return announcer;
    announcer = document.createElement('div');
    announcer.setAttribute('aria-live', 'polite');
    announcer.classList.add('visually-hidden');
    document.body.append(announcer);
    return announcer;
  };

  const spokenText = (node) => {
    const copy = node.cloneNode(true);
    copy.querySelectorAll('[aria-hidden="true"]').forEach((n) => n.remove());
    copy.querySelectorAll('[role="img"][aria-label]').forEach((n) => {
      n.replaceWith(`${n.getAttribute('aria-label')}: `);
    });
    return copy.textContent.replace(/\s+/g, ' ').trim();
  };

  const announceError = (el) => {
    const error = document.getElementById(el.dataset.error || '');
    if (!error) return;
    const live = ensureAnnouncer();
    const label = el.labels?.[0] ? `${spokenText(el.labels[0])}: ` : '';
    clearTimeout(announceTimer);
    live.textContent = '';
    announcedField = el;
    announceTimer = setTimeout(() => {
      live.textContent = label + spokenText(error);
    }, 500);
  };

  const isRadioInvalid = (el) => {
    if (supportsUserInvalid) return el.matches(':user-invalid');
    return el.classList.contains('user-invalid-fallback');
  };

  const syncRatingGroupState = (el) => {
    const fieldset = el.closest('.rating-fieldset');
    if (!fieldset) return;
    const radios = [...fieldset.querySelectorAll('input[type="radio"]')];
    const anyInvalid = radios.some((r) => isRadioInvalid(r));
    fieldset.classList.toggle('rating-invalid', anyInvalid);
  };

  const syncAria = (el, announce = false) => {
    if (!el.matches?.('input, select, textarea')) return;

    let invalid;
    if (supportsUserInvalid) {
      invalid = el.matches(':user-invalid');
    } else {
      const state = dirtyState.get(el);
      invalid = Boolean(state?.hasBlurred && !el.validity.valid);
      el.classList.toggle('user-invalid-fallback', invalid);
    }

    if (invalid) {
      if (announce && !announced.has(el)) {
        announceError(el);
        announced.add(el);
      }
      el.setAttribute('aria-invalid', 'true');
      linkError(el, true);
      flagged.add(el);
    } else if (flagged.has(el) || el.getAttribute('aria-invalid') !== 'true') {
      el.setAttribute('aria-invalid', 'false');
      linkError(el, false);
      flagged.delete(el);
      announced.delete(el);
      if (announcedField === el && announcer) {
        clearTimeout(announceTimer);
        announcer.textContent = '';
      }
    }

    syncRatingGroupState(el);
  };

  const updateStarLabel = (fieldset) => {
    const output = fieldset.querySelector('[data-rating-text]');
    if (!output) return;
    const checked = fieldset.querySelector('input[type="radio"]:checked');
    const value = checked ? Number(checked.value) : 0;
    output.textContent = PUAN_METINLERI[value] || 'Henüz puan seçilmedi';
  };

  const updateCharCount = (textarea) => {
    const counterId = textarea.dataset.counter;
    if (!counterId) return;
    const counter = document.getElementById(counterId);
    if (!counter) return;
    const maxLen = textarea.getAttribute('maxlength') || '500';
    counter.textContent = `${textarea.value.length} / ${maxLen} karakter`;
  };

  const initForm = (form) => {
    form.querySelectorAll('input, select, textarea').forEach((el) => {
      if (!el.hasAttribute('aria-invalid')) {
        el.setAttribute('aria-invalid', 'false');
      }
      syncAria(el);
    });

    form.querySelectorAll('.rating-fieldset').forEach((fieldset) => {
      updateStarLabel(fieldset);
      fieldset.addEventListener('change', (e) => {
        updateStarLabel(fieldset);
        const radios = fieldset.querySelectorAll('input[type="radio"]');
        radios.forEach((r) => {
          if (!supportsUserInvalid) {
            dirtyState.set(r, { hasInteracted: true, hasBlurred: true });
          }
          syncAria(r, e.target === r);
        });
      });
    });

    form.querySelectorAll('textarea[data-counter]').forEach((textarea) => {
      updateCharCount(textarea);
      textarea.addEventListener('input', () => updateCharCount(textarea));
    });

    form.addEventListener(
      'blur',
      (e) => {
        const el = e.target;
        if (!supportsUserInvalid && el.matches?.('input, select, textarea')) {
          const prev = dirtyState.get(el) || { hasInteracted: false, hasBlurred: false };
          prev.hasBlurred = true;
          dirtyState.set(el, prev);
        }
        syncAria(el, true);
      },
      true
    );

    form.addEventListener('input', (e) => {
      const el = e.target;
      if (!supportsUserInvalid && el.matches?.('input, select, textarea')) {
        const prev = dirtyState.get(el) || { hasInteracted: false, hasBlurred: false };
        prev.hasInteracted = true;
        dirtyState.set(el, prev);
      }
      if (el.hasAttribute?.('aria-invalid')) {
        syncAria(el);
      }
    });

    form.addEventListener(
      'invalid',
      (e) => {
        const el = e.target;
        if (!supportsUserInvalid) {
          dirtyState.set(el, { hasInteracted: true, hasBlurred: true });
        }
        announced.add(el);
        syncAria(el);
      },
      true
    );

    form.addEventListener('submit', (e) => {
      if (!form.checkValidity()) {
        e.preventDefault();
        const firstInvalid = form.querySelector(':invalid');
        if (firstInvalid) {
          firstInvalid.focus();
          if (typeof form.reportValidity === 'function') {
            form.reportValidity();
          }
        }
        return;
      }

      const submitBtn = form.querySelector('button[type="submit"]');
      if (submitBtn) {
        submitBtn.disabled = true;
        submitBtn.dataset.originalText = submitBtn.textContent || '';
        submitBtn.textContent = 'Kaydediliyor...';
      }
    });

    form.addEventListener('reset', () => {
      setTimeout(() => {
        form.querySelectorAll('input, select, textarea').forEach((el) => {
          dirtyState.delete(el);
          el.classList.remove('user-invalid-fallback');
          syncAria(el);
        });
        form.querySelectorAll('.rating-fieldset').forEach(updateStarLabel);
        form.querySelectorAll('textarea[data-counter]').forEach(updateCharCount);
      });
    });
  };

  document.addEventListener('DOMContentLoaded', () => {
    document.querySelectorAll('form[data-degerlendirme-form]').forEach(initForm);
  });
})();
