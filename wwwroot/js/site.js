(function () {
    "use strict";

    // Confirmation dialogs: <form data-confirm="Are you sure?"> or <button data-confirm="...">
    document.addEventListener("submit", function (e) {
        var form = e.target;
        var submitter = e.submitter;
        var message = (submitter && submitter.getAttribute("data-confirm")) || form.getAttribute("data-confirm");
        if (message && !window.confirm(message)) {
            e.preventDefault();
            return;
        }
        // Loading state (only when the form is valid and the submission continues)
        setTimeout(function () {
            if (e.defaultPrevented) return;
            var btn = submitter || form.querySelector("button[type=submit]");
            if (btn && !btn.hasAttribute("data-no-loading")) {
                btn.disabled = true;
                btn.insertAdjacentHTML("afterbegin", '<span class="spinner-border spinner-border-sm me-1" aria-hidden="true"></span>');
            }
        }, 0);
    });

    // Re-enable buttons when the page is restored from the back/forward cache.
    window.addEventListener("pageshow", function (e) {
        if (!e.persisted) return;
        document.querySelectorAll("button[type=submit][disabled]").forEach(function (b) {
            b.disabled = false;
            var s = b.querySelector(".spinner-border");
            if (s) s.remove();
        });
    });

    // Auto-dismiss success alerts
    document.querySelectorAll(".alert-success").forEach(function (a) {
        setTimeout(function () {
            if (window.bootstrap && a.isConnected) bootstrap.Alert.getOrCreateInstance(a).close();
        }, 6000);
    });
})();

// Helper used by the dashboards: window.ccChart(canvasId, type, labels, values, label)
window.ccChart = function (id, type, labels, values, label) {
    var el = document.getElementById(id);
    if (!el || !window.Chart) return;
    var palette = ["#4f46e5", "#2563eb", "#0ea5e9", "#14b8a6", "#f59e0b", "#ef4444", "#8b5cf6", "#64748b"];
    var isCircle = type === "doughnut" || type === "pie";
    new Chart(el, {
        type: type,
        data: {
            labels: labels,
            datasets: [{
                label: label,
                data: values,
                backgroundColor: isCircle ? palette : "rgba(79,70,229,.75)",
                borderColor: isCircle ? "#fff" : "#4f46e5",
                borderWidth: isCircle ? 2 : 1,
                borderRadius: type === "bar" ? 6 : 0,
                tension: .3,
                fill: type === "line"
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: { legend: { display: isCircle, position: "bottom" } },
            scales: isCircle ? {} : { y: { beginAtZero: true, ticks: { precision: 0 } } }
        }
    });
};
