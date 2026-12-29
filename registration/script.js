(() => {
    const form = document.querySelector("#registration-form");
    const fields = form.querySelector("fieldset");
    const status = document.querySelector("#login-error");
    const loginLink = document.querySelector("#login-link");
    const match = /^\/registration\/([A-Za-z0-9_-]+)\/?$/.exec(location.pathname);
    const token = match?.[1];

    const missingInvitation = "Откройте ссылку-приглашение, которую вы получили.";
    const invalidInvitation = "Ссылка истекла, уже использована или недействительна. Запросите новую.";

    function stop(message) {
        form.reset();
        fields.hidden = true;
        status.textContent = message;
        loginLink.hidden = false;
    }

    function post(path, body) {
        return fetch(path, {
            method: "POST",
            credentials: "same-origin",
            cache: "no-store",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(body),
        });
    }

    async function validateInvitation() {
        if (!token) {
            stop(missingInvitation);
            return;
        }

        try {
            const response = await post("/api/auth/registration/validate", { token });

            if (response.status === 404 || response.status === 410) {
                stop(invalidInvitation);
                return;
            }

            if (response.status !== 204) throw new Error();
            status.textContent = "";
            fields.disabled = false;
        } catch {
            status.textContent = "Не удалось проверить ссылку. Обновите страницу для повторной попытки.";
        }
    }

    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (fields.disabled || !token) return;

        const values = new FormData(form);
        const name = values.get("name").trim();
        const login = values.get("login").trim();
        const password = values.get("password");

        if (name.length < 2 || !/^\p{L}+(?:[ '’-]\p{L}+)*$/u.test(name)) {
            status.textContent = "Имя должно состоять из букв и содержать минимум 2 символа. " +
                "Между частями имени допустим один пробел, дефис или апостроф.";
            form.elements.name.focus();
            return;
        }

        if (!/^[A-Za-z0-9][A-Za-z0-9._-]+$/.test(login)) {
            status.textContent = "Логин должен содержать минимум 2 символа и начинаться с латинской буквы или цифры. " +
                "Далее можно использовать латинские буквы, цифры, точку, дефис и подчёркивание.";
            form.elements.login.focus();
            return;
        }

        if (password !== values.get("passwordConfirmation")) {
            status.textContent = "Пароли не совпадают.";
            form.elements.passwordConfirmation.focus();
            return;
        }

        fields.disabled = true;
        status.textContent = "";

        try {
            const response = await post("/api/auth/registration", { token, name, login, password });

            if (response.status === 201 || response.status === 204) {
                form.reset();
                location.replace("/autoriztion/autorization.html");
                return;
            }

            if (response.status === 404 || response.status === 410) {
                stop(invalidInvitation);
                return;
            }

            const error = await response.json().catch(() => null);
            status.textContent = error?.message ?? "Не удалось зарегистрироваться.";
            fields.disabled = false;

            if (response.status === 409) form.elements.login.focus();
        } catch {
            status.textContent = "Не удалось связаться с сервером. Попробуйте ещё раз.";
            fields.disabled = false;
        }
    });

    void validateInvitation();
})();