// Shopping cart kept in a cookie (the plan removed the Cart / CartItem / Favorite tables).
// The cookie holds a small list like [{ v: "<variantId>", q: 2 }]. The server reads it at checkout
// and re-checks price and stock, so the cookie is never trusted for money.
(function () {
    var KEY = "athathi_cart";

    function read() {
        try {
            var items = JSON.parse(Athathi.getCookie(KEY) || "[]");
            return Array.isArray(items) ? items : [];
        } catch (e) { return []; }
    }
    function write(items) { Athathi.setCookie(KEY, JSON.stringify(items), 30); render(); }
    function count() { return read().reduce(function (sum, i) { return sum + i.q; }, 0); }

    function add(variantId, qty) {
        var items = read();
        var found = items.find(function (i) { return i.v === variantId; });
        if (found) { found.q += qty || 1; } else { items.push({ v: variantId, q: qty || 1 }); }
        write(items);
    }
    function setQuantity(variantId, qty) {
        var items = read().map(function (i) { return i.v === variantId ? { v: i.v, q: qty } : i; })
                          .filter(function (i) { return i.q > 0; });
        write(items);
    }
    function remove(variantId) { write(read().filter(function (i) { return i.v !== variantId; })); }
    function clear() { write([]); }

    // Shows the number of items in every [data-cart-count] badge.
    function render() {
        var n = count();
        document.querySelectorAll("[data-cart-count]").forEach(function (el) { el.textContent = n; });
    }

    window.AthathiCart = { items: read, add: add, setQuantity: setQuantity, remove: remove, clear: clear, count: count };

    document.addEventListener("DOMContentLoaded", function () {
        render();
        // Any button with data-add-to-cart="<variantId>" adds that variant.
        document.querySelectorAll("[data-add-to-cart]").forEach(function (btn) {
            btn.addEventListener("click", function () { add(btn.getAttribute("data-add-to-cart"), 1); });
        });
    });
})();
