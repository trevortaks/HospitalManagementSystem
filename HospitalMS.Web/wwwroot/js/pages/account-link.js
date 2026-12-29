// Pages opened from a link in an email. The secret stands behind the '#', which browsers do not send to servers,
// so it is moved into the form here. Without this script the person can paste it.
(() => {
    const field = document.querySelector('[data-link-token]');
    if (!field) return;
    if (location.hash.length > 1) {
        field.value = decodeURIComponent(location.hash.slice(1));
        history.replaceState(null, '', location.pathname); // not left in the address bar or the history
    }
    if (field.value) field.closest('[data-link-token-field]').hidden = true;
})();
