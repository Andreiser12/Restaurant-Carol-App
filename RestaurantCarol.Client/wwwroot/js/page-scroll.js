// Scrolls the page so that the element is at the top of the screen (used by Menu management:
// pressing "Edit" on a dish lower in the table brings the form with its data into view).
// Users who asked the system for less motion get a jump instead of the smooth scroll.
window.carolScroll = {
    toTop: function (selector) {
        var element = document.querySelector(selector);
        if (!element) return;
        var reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
        element.scrollIntoView({ behavior: reduce ? "auto" : "smooth", block: "start" });
    }
};
