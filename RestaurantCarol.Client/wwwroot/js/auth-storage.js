// Keeps the authentication token in localStorage (called from CustomAuthStateProvider).
// It is in a separate file, not in index.html, so the CSP policy can forbid inline scripts.
window.blazorAuth = {
    get: function (key) {
        try { return localStorage.getItem(key); } catch (e) { return null; }
    },
    set: function (key, value) {
        try { localStorage.setItem(key, value); } catch (e) {}
    },
    remove: function (key) {
        try { localStorage.removeItem(key); } catch (e) {}
    }
};
