(function () {
    "use strict";

    var COPIED_FOR_MS = 1500;

    document.addEventListener("click", function (event) {
        var button = event.target.closest("[data-copy-value]");
        if (!button) {
            return;
        }

        event.preventDefault();
        event.stopPropagation();
        navigator.clipboard.writeText(button.dataset.copyValue).then(function () {
            var icon = button.querySelector("i");
            icon.classList.replace("bi-copy", "bi-check2");
            button.title = "Copied";
            window.setTimeout(function () {
                icon.classList.replace("bi-check2", "bi-copy");
                button.title = "Copy";
            }, COPIED_FOR_MS);
        });
    });
})();
