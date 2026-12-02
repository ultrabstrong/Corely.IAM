(function () {
    const link = document.querySelector('[data-oauth-return]');
    if (link) {
        window.location.assign(link.getAttribute('href'));
    }
})();
