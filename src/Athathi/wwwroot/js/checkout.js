// Checkout page helper:
// 1) before the form is sent, copy the cart cookie into a hidden field
//    so the server receives exactly what the customer sees;
// 2) the +/-/remove buttons on the cart table edit the cookie and reload the page;
// 3) choosing a saved address fills the delivery fields;
// 4) on the payment result page (placed=1) the cart is emptied.
document.addEventListener("DOMContentLoaded", function () {
    var form = document.getElementById("checkout-form");
    var field = document.getElementById("CartJson");
    if (form && field) {
        form.addEventListener("submit", function () { field.value = JSON.stringify(AthathiCart.items()); });
    }

    document.querySelectorAll("[data-cart-plus]").forEach(function (btn) {
        btn.addEventListener("click", function () {
            var id = btn.getAttribute("data-cart-plus");
            var line = AthathiCart.items().find(function (i) { return i.v === id; });
            AthathiCart.setQuantity(id, (line ? line.q : 0) + 1);
            location.reload();
        });
    });
    document.querySelectorAll("[data-cart-minus]").forEach(function (btn) {
        btn.addEventListener("click", function () {
            var id = btn.getAttribute("data-cart-minus");
            var line = AthathiCart.items().find(function (i) { return i.v === id; });
            AthathiCart.setQuantity(id, (line ? line.q : 1) - 1);
            location.reload();
        });
    });
    document.querySelectorAll("[data-cart-remove]").forEach(function (btn) {
        btn.addEventListener("click", function () {
            AthathiCart.remove(btn.getAttribute("data-cart-remove"));
            location.reload();
        });
    });

    var addressSelect = document.getElementById("AddressId");
    if (addressSelect) {
        addressSelect.addEventListener("change", function () {
            var option = addressSelect.options[addressSelect.selectedIndex];
            ["city", "area", "street", "building", "apartment"].forEach(function (name) {
                var input = document.getElementById("Shipping" + name.charAt(0).toUpperCase() + name.slice(1));
                var value = option.getAttribute("data-" + name);
                if (input && value) input.value = value;
            });
        });
    }

    if (document.body.getAttribute("data-placed") === "1") {
        AthathiCart.clear();
    }
});
