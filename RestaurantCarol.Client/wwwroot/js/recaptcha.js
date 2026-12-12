// Google reCAPTCHA v2 ("Nu sunt robot"), folosit de componenta Blazor Components/Captcha.razor.
// Scriptul Google se incarca doar cand o pagina are nevoie de el (login, inregistrare).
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
                script.src = 'https://www.google.com/recaptcha/api.js?onload=carolCaptchaLoaded&render=explicit&hl=ro';
                script.async = true;
                script.defer = true;
                script.onerror = function () {
                    loading = null;
                    reject(new Error('reCAPTCHA nu a putut fi incarcat.'));
                };
                document.head.appendChild(script);
            });
        }
        return loading;
    }

    return {
        // Afiseaza casuta in elementul dat si anunta componenta Blazor la fiecare schimbare a tokenului.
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
        // Un token poate fi verificat o singura data: dupa o incercare esuata, casuta trebuie bifata din nou.
        reset: function (widgetId) {
            if (window.grecaptcha && widgetId !== null && widgetId !== undefined) {
                window.grecaptcha.reset(widgetId);
            }
        }
    };
})();
