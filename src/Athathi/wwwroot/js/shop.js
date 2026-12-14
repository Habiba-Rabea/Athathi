// Product page behaviour: gallery, variant choice, quantity, sticky buy bar.
// Adding to the cart itself is done by public.js (it reads the data-cart-* attributes that this file keeps up to date).
(function () {
    'use strict';

    // ---- gallery: a thumbnail changes the big picture
    var stage = document.getElementById('pd-stage');
    var thumbs = document.querySelectorAll('[data-gallery-thumb]');
    thumbs.forEach(function (thumb) {
        thumb.addEventListener('click', function () {
            if (stage) stage.src = thumb.getAttribute('data-gallery-thumb');
            thumbs.forEach(function (t) { t.classList.remove('is-current'); t.setAttribute('aria-pressed', 'false'); });
            thumb.classList.add('is-current'); thumb.setAttribute('aria-pressed', 'true');
            document.querySelectorAll('[data-cart-sync]').forEach(function (b) { b.setAttribute('data-img', thumb.getAttribute('data-gallery-thumb')); });
        });
    });

    // ---- variant + quantity: keep every buy button's data in step with what the visitor chose
    var qtyInput = document.getElementById('pd-qty');
    var buttons = document.querySelectorAll('[data-cart-sync]');
    var priceEl = document.getElementById('pd-price');
    var stickyPrice = document.getElementById('pd-sticky-price');
    var skuEl = document.getElementById('pd-sku');

    function currentQty() {
        var q = parseInt(qtyInput && qtyInput.value, 10);
        return Math.max(1, Math.min(10, isNaN(q) ? 1 : q));
    }
    function syncButtons() {
        var radio = document.querySelector('input[name="variant"]:checked');
        if (!radio) return;
        buttons.forEach(function (b) {
            b.setAttribute('data-cart-add', radio.value);
            b.setAttribute('data-price', radio.getAttribute('data-price'));
            b.setAttribute('data-qty', String(currentQty()));
        });
        if (priceEl) priceEl.textContent = radio.getAttribute('data-price-text');
        if (stickyPrice) stickyPrice.textContent = radio.getAttribute('data-price-text');
        if (skuEl) skuEl.textContent = radio.getAttribute('data-sku');
    }
    document.querySelectorAll('input[name="variant"]').forEach(function (r) { r.addEventListener('change', syncButtons); });

    document.querySelectorAll('[data-qty-step]').forEach(function (b) {
        b.addEventListener('click', function () {
            if (!qtyInput) return;
            qtyInput.value = String(Math.max(1, Math.min(10, currentQty() + parseInt(b.getAttribute('data-qty-step'), 10))));
            syncButtons();
        });
    });
    if (qtyInput) qtyInput.addEventListener('input', syncButtons);

    // ---- sticky buy bar (phones): show it once the main buy box has scrolled out of view
    var sticky = document.getElementById('pd-sticky');
    var main = document.getElementById('pd-add');
    if (sticky && main && 'IntersectionObserver' in window) {
        new IntersectionObserver(function (entries) {
            sticky.hidden = entries[0].isIntersecting || entries[0].boundingClientRect.top > 0;
        }).observe(main);
    } else if (sticky) {
        sticky.hidden = false;
    }
})();
