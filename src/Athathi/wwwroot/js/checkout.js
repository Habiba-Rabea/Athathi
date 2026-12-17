document.addEventListener("DOMContentLoaded", function () {
    var form = document.getElementById("ath-checkout-form") || document.getElementById("checkout-form");
    var field = document.getElementById("ath-cart-json") || document.getElementById("CartJson");
    var submitBtn = document.getElementById("ath-confirm-order");
    var submitting = false;

    function resetSubmit() {
        submitting = false;
        if (submitBtn) {
            submitBtn.disabled = false;
            submitBtn.removeAttribute("aria-busy");
        }
    }

    if (form) {
        form.addEventListener("submit", function (e) {
            if (submitting) {
                e.preventDefault();
                return;
            }
            var items = window.AthathiCart ? window.AthathiCart.items() : [];
            if (field) {
                field.value = JSON.stringify(items);
            }
            if (typeof window.jQuery !== "undefined" && window.jQuery.validator) {
                var $form = window.jQuery(form);
                if ($form.data("validator") && !$form.valid()) {
                    return;
                }
            }
            if (!form.checkValidity()) {
                form.reportValidity();
                return;
            }
            submitting = true;
            if (submitBtn) {
                submitBtn.disabled = true;
                submitBtn.setAttribute("aria-busy", "true");
            }
        });
    }

    document.querySelectorAll(".ath-pick-address").forEach(function (btn) {
        btn.addEventListener("click", function () {
            var map = {
                "Form_AddressId": btn.getAttribute("data-id"),
                "Form_ShippingCity": btn.getAttribute("data-city"),
                "Form_ShippingArea": btn.getAttribute("data-area"),
                "Form_ShippingStreet": btn.getAttribute("data-street"),
                "Form_ShippingBuilding": btn.getAttribute("data-building"),
                "Form_ShippingApartment": btn.getAttribute("data-apartment")
            };
            Object.keys(map).forEach(function (id) {
                var el = document.getElementById(id);
                if (el && map[id]) el.value = map[id];
            });
        });
    });

    document.querySelectorAll("[data-cart-plus]").forEach(function (btn) {
        btn.addEventListener("click", function () {
            var id = btn.getAttribute("data-cart-plus");
            var line = window.AthathiCart.items().find(function (i) { return i.v === id; });
            window.AthathiCart.setQuantity(id, (line ? line.q : 0) + 1);
            location.reload();
        });
    });

    document.querySelectorAll("[data-cart-minus]").forEach(function (btn) {
        btn.addEventListener("click", function () {
            var id = btn.getAttribute("data-cart-minus");
            var line = window.AthathiCart.items().find(function (i) { return i.v === id; });
            window.AthathiCart.setQuantity(id, (line ? line.q : 1) - 1);
            location.reload();
        });
    });

    document.querySelectorAll("[data-cart-remove]").forEach(function (btn) {
        btn.addEventListener("click", function () {
            window.AthathiCart.remove(btn.getAttribute("data-cart-remove"));
            location.reload();
        });
    });

    var clearBtn = document.getElementById("ath-clear-cart");
    if (clearBtn && window.AthathiCart) {
        clearBtn.addEventListener("click", function () {
            try { localStorage.removeItem("athathi_cart_v1"); } catch (e) { }
            window.AthathiCart.clear();
            location.reload();
        });
    }

    var placedMarker = document.querySelector("[data-placed='1']");
    if (document.body.getAttribute("data-placed") === "1" || placedMarker) {
        try { localStorage.removeItem("athathi_cart_v1"); } catch (e) { }
        if (window.AthathiCart) {
            window.AthathiCart.clear();
        }
    }

    window.addEventListener("pageshow", resetSubmit);
});
