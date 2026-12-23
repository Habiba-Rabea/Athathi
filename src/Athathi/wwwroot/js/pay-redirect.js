// Submitting "Pay": show the transition screen.
document.addEventListener("submit", function (e) {
    var o = document.querySelector(".pay-redirect");
    if (o && /\/Payments\/Start/i.test(e.target.action)) o.hidden = false;
});
window.addEventListener("pageshow", function () { var o = document.querySelector(".pay-redirect"); if (o) o.hidden = true; });

// Result view: keep checking while the bank confirms, then hide the outdated "waiting" banner around the frame.
if (document.querySelector(".pay-result-wait")) {
    setTimeout(function () { window.location.reload(); }, 5000);
} else if (document.querySelector(".pay-result") && window.parent !== window) {
    var banner = window.parent.document.querySelector(".pay-banner");
    if (banner) banner.hidden = true;
}

// Full result page: keep checking while the bank is still confirming.
if (document.querySelector(".pay-banner-wait")) setTimeout(function () { window.location.reload(); }, 5000);

// Payment in a small window: Paymob and the bank use that window, this page stays behind it.
(function () {
    var OPEN = "athathi_pay_open", DONE = "athathi_pay_done";
    var mark = document.querySelector("[data-pay-returned]");
    // Back from the bank inside the small window: hand the result to the main page and close.
    if (mark && mark.dataset.payReturned === "1" && Date.now() - Number(localStorage.getItem(OPEN)) < 30 * 60 * 1000) {
        localStorage.removeItem(OPEN);
        localStorage.setItem(DONE, window.location.href);
        window.close(); // only closes windows opened by a script
    }
    window.addEventListener("storage", function (e) {
        if (e.key !== DONE || !e.newValue || !document.querySelector("[data-pay-popup]")) return;
        localStorage.removeItem(DONE);
        window.location.href = e.newValue;
    });
    document.addEventListener("click", function (e) {
        var btn = e.target.closest("[data-pay-popup]");
        if (!btn) return;
        localStorage.setItem(OPEN, String(Date.now()));
        var w = 520, h = 720;
        var win = window.open(btn.dataset.payPopup, "athathiPay", "popup,width=" + w + ",height=" + h +
            ",left=" + (window.screenX + (window.outerWidth - w) / 2) + ",top=" + (window.screenY + (window.outerHeight - h) / 2));
        if (!win) window.location.href = btn.dataset.payPopup; // popup blocked
    });
})();
