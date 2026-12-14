// Public site behaviour: header shadow, closing menus, show/hide password.
(function () {
    'use strict';

    var nav = document.querySelector('.pl-nav');
    if (nav) {
        var onScroll = function () { nav.classList.toggle('is-scrolled', window.scrollY > 4); };
        onScroll();
        window.addEventListener('scroll', onScroll, { passive: true });
    }

    // Close the account menu and the mobile menu when clicking outside or pressing Escape.
    var menus = document.querySelectorAll('details.pl-user, details.pl-mobile');
    document.addEventListener('click', function (e) {
        menus.forEach(function (m) { if (m.open && !m.contains(e.target)) m.open = false; });
    });
    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape') menus.forEach(function (m) { m.open = false; });
    });
    // Following a link inside the mobile menu (for example #how-it-works) closes it.
    document.querySelectorAll('.pl-mobile a').forEach(function (a) {
        a.addEventListener('click', function () { var d = a.closest('details'); if (d) d.open = false; });
    });

    // Show / hide password.
    document.querySelectorAll('[data-toggle-password]').forEach(function (btn) {
        btn.addEventListener('click', function () {
            var input = document.getElementById(btn.getAttribute('data-toggle-password'));
            if (!input) return;
            var show = input.type === 'password';
            input.type = show ? 'text' : 'password';
            btn.setAttribute('aria-pressed', show ? 'true' : 'false');
            btn.classList.toggle('is-on', show);
        });
    });

    // ------------------------------------------------------------------ cart
    // Same storage as before: localStorage "athathi_cart_v1" for the page, and the cookie "athathi_cart"
    // ([{ v: variantId, q: quantity }]) that the server reads at checkout. Price and stock are re-checked there.
    var KEY = 'athathi_cart_v1';
    var GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

    function readCart() {
        try {
            var raw = JSON.parse(localStorage.getItem(KEY) || '[]');
            return Array.isArray(raw) ? raw.filter(function (x) { return x && GUID.test(String(x.id || '')); }) : [];
        } catch (e) { return []; }
    }
    function writeCart(items) {
        try { localStorage.setItem(KEY, JSON.stringify(items)); } catch (e) { /* private mode: the cookie below still works */ }
        var compact = items.map(function (x) { return { v: x.id, q: Number(x.qty || 1) }; });
        document.cookie = 'athathi_cart=' + encodeURIComponent(JSON.stringify(compact)) + '; path=/; max-age=' + (60 * 60 * 24 * 7) + '; SameSite=Lax';
        showCount(items);
    }
    function showCount(items) {
        var n = (items || readCart()).reduce(function (sum, i) { return sum + Number(i.qty || 0); }, 0);
        document.querySelectorAll('[data-cart-count]').forEach(function (el) { el.textContent = String(n); });
        return n;
    }

    var toastTimer;
    function toast(text) {
        var el = document.getElementById('pl-toast');
        if (!el) {
            el = document.createElement('div');
            el.id = 'pl-toast'; el.className = 'pl-toast'; el.setAttribute('role', 'status'); el.setAttribute('aria-live', 'polite');
            document.body.appendChild(el);
        }
        var link = document.body.dataset.checkoutUrl;
        el.textContent = '';
        var span = document.createElement('span'); span.textContent = '✓ ' + text; el.appendChild(span);
        if (link) {
            var a = document.createElement('a'); a.href = link; a.textContent = document.body.dataset.msgViewCart || 'View cart'; el.appendChild(a);
        }
        el.classList.add('is-visible');
        clearTimeout(toastTimer);
        toastTimer = setTimeout(function () { el.classList.remove('is-visible'); }, 3200);
    }

    document.addEventListener('click', function (e) {
        var btn = e.target.closest('[data-cart-add]');
        if (!btn || btn.disabled) return;
        var id = (btn.getAttribute('data-cart-add') || '').trim();
        if (!GUID.test(id)) return;

        var qty = Math.max(1, Math.min(99, parseInt(btn.getAttribute('data-qty') || '1', 10) || 1));
        var cart = readCart();
        var found = cart.find(function (x) { return x.id === id; });
        if (found) found.qty = Number(found.qty || 0) + qty;
        else cart.push({ id: id, title: btn.dataset.title || '', vendor: btn.dataset.vendor || '', price: Number(btn.dataset.price || 0), img: btn.dataset.img || '', qty: qty });
        writeCart(cart);

        if (btn.hasAttribute('data-cart-redirect') && document.body.dataset.checkoutUrl) {
            window.location.href = document.body.dataset.checkoutUrl;
            return;
        }

        var message = document.body.dataset.msgAdded || 'Added to cart';
        var label = btn.querySelector('[data-cart-label]');
        if (label && !btn.classList.contains('is-added')) {
            var previous = label.textContent;
            btn.classList.add('is-added'); label.textContent = '✓ ' + message;
            setTimeout(function () { btn.classList.remove('is-added'); label.textContent = previous; }, 1400);
        }
        document.querySelectorAll('.pl-badge').forEach(function (b) {
            b.classList.remove('is-bump'); void b.offsetWidth; b.classList.add('is-bump');
        });
        toast(message);
    });

    // Keep the cookie in step with the page and show the number in the header.
    writeCart(readCart());
})();
