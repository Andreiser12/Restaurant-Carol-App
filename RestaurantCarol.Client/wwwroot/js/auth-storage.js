// Pastrarea tokenului de autentificare in localStorage (apelat din CustomAuthStateProvider).
// E intr-un fisier separat, nu in index.html, ca politica CSP sa poata interzice scripturile inline.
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
