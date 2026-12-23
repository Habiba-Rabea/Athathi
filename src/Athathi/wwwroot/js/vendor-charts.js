// Builds the vendor charts from the rows of the vendor's own Orders page.
(function () {
    var box = document.querySelector(".vchart");
    if (!box) return;
    function el(tag, cls, text) { var e = document.createElement(tag); e.className = cls || ""; if (text !== undefined) e.textContent = text; return e; }
    fetch(box.dataset.src, { credentials: "same-origin" }).then(function (r) { if (!r.ok) throw 0; return r.text(); }).then(function (t) {
        var rows = [].slice.call(new DOMParser().parseFromString(t, "text/html").querySelectorAll("tr[data-month]"));
        var paid = rows.filter(function (r) { return r.dataset.paid === "1"; });
        var sales = paid.reduce(function (sum, r) { return sum + Number(r.dataset.total); }, 0);
        document.querySelectorAll('[data-kpi="orders"]').forEach(function (e) { e.textContent = rows.length; });
        document.querySelectorAll('[data-kpi="sales"]').forEach(function (e) { e.textContent = Math.round(sales).toLocaleString(); });
        var cols = box.querySelector(".vchart-cols"), list = box.querySelector(".vchart-status");
        if (!rows.length) { cols.textContent = list.textContent = box.dataset.empty; return; }
        var months = [], now = new Date();
        for (var i = 5; i >= 0; i--) {
            var d = new Date(now.getFullYear(), now.getMonth() - i, 1);
            var key = d.getFullYear() + "-" + String(d.getMonth() + 1).padStart(2, "0");
            months.push({ key: key, name: d.toLocaleDateString(document.documentElement.lang, { month: "short" }), sum: 0 });
        }
        var status = {};
        rows.forEach(function (r) {
            status[r.dataset.status] = (status[r.dataset.status] || 0) + 1;
            months.forEach(function (m) { if (m.key === r.dataset.month && r.dataset.paid === "1") m.sum += Number(r.dataset.total); });
        });
        var max = Math.max.apply(null, months.map(function (m) { return m.sum; })) || 1;
        months.forEach(function (m) {
            var c = el("div"), bar = el("i");
            bar.style.height = (m.sum / max * 150) + "px";
            c.append(el("strong", "", Math.round(m.sum).toLocaleString()), bar, el("span", "", m.name));
            cols.appendChild(c);
        });
        var colors = ["#b8894a", "#2f7d55", "#2b2118", "#b3402f", "#5b7fa6", "#8a7a68"];
        var ring = el("div", "vring"), legend = el("ul", "vlegend"), at = 0, stops = [];
        Object.keys(status).forEach(function (k, i) {
            var c = colors[i % colors.length], next = at + status[k] * 100 / rows.length;
            stops.push(c + " " + at + "% " + next + "%");
            at = next;
            var li = el("li");
            li.style.setProperty("--c", c);
            li.append(el("span", "", k), el("strong", "", status[k]));
            legend.appendChild(li);
        });
        ring.style.background = "conic-gradient(" + stops.join(",") + ")";
        ring.appendChild(el("b", "", rows.length));
        list.append(ring, legend);
    }).catch(function () { box.hidden = true; });
})();
