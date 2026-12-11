// Pantallas de acceso: mostrar/ocultar contraseña y estado de carga al enviar.
(() => {
    const form = document.getElementById("loginForm");
    const password = document.getElementById("password");
    const toggle = document.getElementById("togglePassword");
    const submit = document.getElementById("submitBtn");

    if (toggle && password) {
        toggle.addEventListener("click", () => {
            const mostrando = password.type === "text";

            password.type = mostrando ? "password" : "text";
            toggle.setAttribute("aria-pressed", String(!mostrando));
            toggle.setAttribute(
                "aria-label",
                mostrando ? "Mostrar contraseña" : "Ocultar contraseña");
            toggle.querySelector("i").className =
                mostrando ? "bi bi-eye" : "bi bi-eye-slash";
        });
    }

    if (form && submit) {
        form.addEventListener("submit", () => {
            if (!form.checkValidity()) {
                return;
            }

            submit.disabled = true;
            submit.classList.add("is-loading");
            submit.querySelector(".auth-label-text").textContent = "Ingresando…";
        });
    }
})();
