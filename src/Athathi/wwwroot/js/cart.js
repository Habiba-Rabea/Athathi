(function () {
    var KEY = "athathi_cart";
    var STORAGE_KEY = "athathi_cart_v1";
    function toPositiveInt(val, fallback) {
        var n = Number(val);
        return Number.isFinite(n) && n > 0 ? Math.floor(n) : fallback;
    }
    function read() {
        try {
            var items = JSON.parse(Athathi.getCookie(KEY) || "[]");
            if (!Array.isArray(items)) return [];
            return items
                .filter(function (i) { return i && typeof i.v === "string" && i.v.length > 0; })
                .map(function (i) { return { v: i.v, q: toPositiveInt(i.q, 0) }; })
                .filter(function (i) { return i.q > 0; });
        } catch (e) { return []; }
    }

    function write(items) { Athathi.setCookie(KEY, JSON.stringify(items), 30); render(); }
    function count() { return read().reduce(function (sum, i) { return sum + i.q; }, 0); }

    function add(variantId, qty) {
        if (!variantId) return;
        var addQty = toPositiveInt(qty, 1);
        var items = read();
        var found = items.find(function (i) { return i.v === variantId; });
        if (found) { found.q += addQty; } else { items.push({ v: variantId, q: addQty }); }
        write(items);
    }

    function setQuantity(variantId, qty) {
        var nextQty = Number(qty);
        if (!Number.isFinite(nextQty) || nextQty <= 0) {
            remove(variantId);
            return;
        }
        var items = read().map(function (i) {
            return i.v === variantId ? { v: i.v, q: Math.floor(nextQty) } : i;
        });
        write(items);
    }

    function remove(variantId) { write(read().filter(function (i) { return i.v !== variantId; })); }

    function clear() {
        try {
            localStorage.removeItem(STORAGE_KEY);
        } catch (e) { }
        write([]);
    }

    function render() {
        var n = count();
        document.querySelectorAll("[data-cart-count]").forEach(function (el) { el.textContent = String(n); });
    }

    window.AthathiCart = { items: read, add: add, setQuantity: setQuantity, remove: remove, clear: clear, count: count };

    document.addEventListener("DOMContentLoaded", function () {
        render();
        document.querySelectorAll("[data-add-to-cart]").forEach(function (btn) {
            btn.addEventListener("click", function () { add(btn.getAttribute("data-add-to-cart"), 1); });
        });
    });
})();
