// Draws a bar chart from the count cards of the vendor / customer dashboards (money cards are left out).
(function () {
    var grid = document.querySelector(".ath-kpi-grid");
    if (!grid) return;
    var rows = [].map.call(grid.querySelectorAll(".ath-kpi-card"), function (c) {
        var v = c.querySelector(".ath-kpi-value:not(.ath-money)"), l = c.querySelector(".ath-card-meta");
        return v && l ? { l: l.textContent.trim(), v: parseInt(v.textContent, 10) } : null;
    }).filter(function (r) { return r && !isNaN(r.v); });
    if (rows.length < 2) return;
    var max = Math.max.apply(null, rows.map(function (r) { return r.v; })) || 1;
    var box = document.createElement("div");
    box.className = "card dash-chart";
    rows.forEach(function (r) {
        var d = document.createElement("div");
        d.className = "dash-bar";
        d.innerHTML = "<span></span><i><b></b></i><strong></strong>";
        d.querySelector("span").textContent = r.l;
        d.querySelector("strong").textContent = r.v;
        d.querySelector("b").style.width = (r.v * 100 / max) + "%";
        box.appendChild(d);
    });
    grid.after(box);
})();

