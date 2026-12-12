// Google reCAPTCHA v2 ("I'm not a robot"), used by the Blazor component Components/Captcha.razor.
// The Google script is loaded only when a page needs it (login, register).
window.carolCaptcha = (function () {
    var loading = null;

    function load() {
        if (window.grecaptcha && window.grecaptcha.render) {
            return Promise.resolve();
        }
        if (!loading) {
            loading = new Promise(function (resolve, reject) {
                window.carolCaptchaLoaded = function () { resolve(); };
                var script = document.createElement('script');
                script.src = 'https://www.google.com/recaptcha/api.js?onload=carolCaptchaLoaded&render=explicit&hl=en';
                script.async = true;
                script.defer = true;
                script.onerror = function () {
                    loading = null;
                    reject(new Error('reCAPTCHA could not be loaded.'));
                };
                document.head.appendChild(script);
            });
        }
        return loading;
    }

    return {
        // Shows the box in the given element and notifies the Blazor component on every token change.
        render: async function (element, siteKey, dotNetRef) {
            await load();
            return window.grecaptcha.render(element, {
                sitekey: siteKey,
                theme: 'dark',
                callback: function (token) { dotNetRef.invokeMethodAsync('OnTokenReceived', token); },
                'expired-callback': function () { dotNetRef.invokeMethodAsync('OnTokenReceived', null); },
                'error-callback': function () { dotNetRef.invokeMethodAsync('OnTokenReceived', null); }
            });
        },
        // A token can be verified only once: after a failed attempt, the box must be ticked again.
        reset: function (widgetId) {
            if (window.grecaptcha && widgetId !== null && widgetId !== undefined) {
                window.grecaptcha.reset(widgetId);
            }
        }
    };
})();
