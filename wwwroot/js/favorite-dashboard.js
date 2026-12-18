(() => {
    const dashboard = document.getElementById('todayDashboard');
    const errorBox = document.getElementById('dashboardRequestError');
    if (!dashboard || !errorBox) return;

    let requestPending = false;

    const setBusy = busy => {
        dashboard.setAttribute('aria-busy', busy ? 'true' : 'false');
        dashboard.querySelectorAll('form[data-dashboard-ajax] button[type="submit"]').forEach(button => {
            button.disabled = busy;
        });
    };

    document.addEventListener('submit', async event => {
        const form = event.target.closest?.('form[data-dashboard-ajax]');
        if (!form || !dashboard.contains(form) || event.defaultPrevented) return;

        event.preventDefault();
        if (requestPending) return;

        requestPending = true;
        errorBox.hidden = true;
        const favoritesWereOpen = dashboard.querySelector('.favorites-card')?.open === true;
        const submitButton = event.submitter;
        const originalButtonText = submitButton?.textContent;
        setBusy(true);
        if (submitButton) submitButton.textContent = '処理中…';

        try {
            const response = await fetch(form.action, {
                method: 'POST',
                body: new FormData(form),
                headers: { 'X-Requested-With': 'XMLHttpRequest' },
                credentials: 'same-origin'
            });

            if (response.redirected) {
                window.location.assign(response.url);
                return;
            }
            if (!response.ok) throw new Error(`HTTP ${response.status}`);

            dashboard.innerHTML = await response.text();
            const refreshedFavorites = dashboard.querySelector('.favorites-card');
            if (favoritesWereOpen && refreshedFavorites) refreshedFavorites.open = true;
        } catch (error) {
            setBusy(false);
            if (submitButton && originalButtonText) submitButton.textContent = originalButtonText;
            errorBox.textContent = '処理に失敗しました。通信状態を確認して、もう一度お試しください。';
            errorBox.hidden = false;
        } finally {
            requestPending = false;
            dashboard.removeAttribute('aria-busy');
        }
    });
})();
