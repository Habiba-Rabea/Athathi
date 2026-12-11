// Payment page: counts down the stock hold ("Pay within mm:ss") and reloads the page when it ends,
// so the customer sees the cancelled state instead of paying for pieces that were released.
document.addEventListener("DOMContentLoaded", function () {
    document.querySelectorAll("[data-pay-before]").forEach(function (el) {
        var end = new Date(el.getAttribute("data-pay-before")).getTime();
        if (isNaN(end)) return;

        function tick() {
            var left = Math.max(0, Math.floor((end - Date.now()) / 1000));
            var m = String(Math.floor(left / 60)).padStart(2, "0");
            var s = String(left % 60).padStart(2, "0");
            el.textContent = m + ":" + s;
            if (left <= 0) { clearInterval(timer); setTimeout(function () { location.reload(); }, 3000); }
        }
        var timer = setInterval(tick, 1000);
        tick();
    });
});
