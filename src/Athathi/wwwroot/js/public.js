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
})();
