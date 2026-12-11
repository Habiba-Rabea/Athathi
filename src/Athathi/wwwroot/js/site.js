// Small helpers shared by every page.
window.Athathi = {
    // Reads one cookie by name (returns "" when it does not exist).
    getCookie: function (name) {
        var match = document.cookie.split("; ").find(function (c) { return c.indexOf(name + "=") === 0; });
        return match ? decodeURIComponent(match.substring(name.length + 1)) : "";
    },
    // Writes a cookie that lasts `days` days for the whole site.
    setCookie: function (name, value, days) {
        var expires = new Date(Date.now() + days * 864e5).toUTCString();
        document.cookie = name + "=" + encodeURIComponent(value) + "; expires=" + expires + "; path=/; SameSite=Lax";
    }
};
