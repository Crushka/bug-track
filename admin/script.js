(() => {
    const home = "/admin/index.html";
    const login = "/autoriztion/autorization.html";
    const api = "/api/admin";

    const panels = [
        { key: "users", title: "Зарегистрированные пользователи", limit: 6, role: "Developer" },
        { key: "testers", title: "Зарегистрированные тестировщики", limit: 6, role: "QA" },
        { key: "projects", title: "Проекты на платформе", limit: 3 },
    ];

    const view = new URLSearchParams(location.search).get("view");
    const selected = panels.find(panel => panel.key === view);
    const content = document.querySelector("#admin-content");
    const status = document.querySelector("#admin-status");
    const dialog = document.querySelector("#admin-dialog");
    const title = document.querySelector("#dialog-title");
    const body = document.querySelector("#dialog-body");
    const actions = document.querySelector("#dialog-actions");
    const dialogStatus = document.querySelector("#dialog-status");
    const plural = new Intl.PluralRules("ru");

    const developerWords = {
        one: "разработчик",
        few: "разработчика",
        many: "разработчиков",
        other: "разработчика",
    };

    let busy = false;

    function element(tag, className = "", text = "") {
        const node = document.createElement(tag);
        node.className = className;
        node.textContent = text;
        return node;
    }

    function button(text, className, onClick) {
        const node = element("button", className, text);
        node.type = "button";
        node.addEventListener("click", onClick);
        return node;
    }

    function link(text, className, href) {
        const node = element("a", className, text);
        node.href = href;
        return node;
    }

    async function request(path, method = "GET", data) {
        const options = { method, credentials: "same-origin", cache: "no-store" };

        if (data !== undefined) {
            options.headers = { "Content-Type": "application/json" };
            options.body = JSON.stringify(data);
        }

        const response = await fetch(path, options);

        if (response.status === 401) {
            location.replace(login);
            throw new Error("Сессия истекла. Войдите снова.");
        }

        if (response.status === 403) {
            throw new Error("Это действие доступно администратору.");
        }

        if (!response.ok) {
            const error = await response.json().catch(() => null);
            throw new Error(error?.message ?? "Не удалось выполнить запрос.");
        }

        return response.status === 204 ? null : response.json();
    }

    function setDialogStatus(message = "", error = false) {
        dialogStatus.textContent = message;
        dialogStatus.toggleAttribute("data-error", error);
    }

    function modalButton(text, handler, variant = "") {
        const className = variant
            ? `admin-modal-button admin-modal-button--${variant}`
            : "admin-modal-button";

        return button(text, className, handler);
    }

    function showDialog(heading, nodes, buttons, size = "") {
        title.textContent = heading;
        body.replaceChildren(...nodes);
        actions.replaceChildren(...buttons);
        dialog.dataset.size = size;
        setDialogStatus();

        if (!dialog.open) dialog.showModal();
        buttons[0]?.focus();
    }

    function closeDialog() {
        dialog.close();
    }

    dialog.addEventListener("cancel", event => {
        if (busy) event.preventDefault();
    });

    dialog.addEventListener("close", () => {
        body.replaceChildren();
        actions.replaceChildren();
        setDialogStatus();
    });

    async function runDialog(operation, onSuccess) {
        if (busy) return;

        busy = true;
        const buttons = [...dialog.querySelectorAll("button:not(:disabled)")];
        buttons.forEach(control => { control.disabled = true; });
        setDialogStatus("Выполняем запрос…");

        try {
            const result = await operation();
            setDialogStatus();
            onSuccess(result);
        } catch (error) {
            setDialogStatus(error.message, true);
        } finally {
            busy = false;
            buttons.forEach(control => { control.disabled = false; });
        }
    }

    function copyable(label, value = "") {
        const row = element("div", "admin-value");
        const input = element("input");
        input.type = "text";
        input.readOnly = true;
        input.value = value;
        input.setAttribute("aria-label", label);
        input.spellcheck = false;

        const copy = button("⧉", "admin-copy", async () => {
            try {
                await navigator.clipboard.writeText(input.value);
                setDialogStatus("Скопировано.");
            } catch {
                input.focus();
                input.select();
                setDialogStatus("Скопируйте выделенный текст вручную.");
            }
        });

        copy.setAttribute("aria-label", `Скопировать: ${label.toLowerCase()}`);
        copy.disabled = !value;
        row.append(element("span", "", label), input, copy);

        return { row, input, copy };
    }

    function showInvitation(role) {
        const value = copyable("Ссылка");
        const note = element("p", "admin-dialog-note",
            "Перешлите эту ссылку пользователю. Она действует 24 часа после создания.");

        const create = modalButton("Создать ссылку", async () => {
            await runDialog(
                () => request(`${api}/registration-invitations`, "POST", { role }),
                result => {
                    const url = new URL(result.url, location.origin);

                    if (url.origin !== location.origin ||
                        !url.pathname.startsWith("/registration/")) {
                        throw new Error("Сервер вернул некорректную ссылку.");
                    }

                    value.input.value = url.href;
                    value.copy.disabled = false;
                    setDialogStatus("Ссылка готова.");
                }
            );

            if (value.input.value) create.disabled = true;
        }, "create");

        showDialog("Добавить пользователя", [value.row, note], [
            modalButton("Назад", closeDialog),
            create,
        ]);
    }

    function confirmRemoval(user, project, goBack) {
        const fromProject = project !== null;
        const heading = fromProject
            ? "Вы действительно хотите удалить пользователя из проекта?"
            : "Вы действительно хотите удалить пользователя?";

        const nodes = [element("p", "admin-dialog-name", user.name)];

        if (fromProject || user.projectId) {
            nodes.push(element("p", "admin-dialog-note",
                "Если это последний участник команды, проект, его чат и багтикеты будут удалены."));
        }

        const userId = encodeURIComponent(user.id);
        const path = fromProject
            ? `${api}/projects/${encodeURIComponent(project.id)}/members/${userId}`
            : `${api}/users/${userId}`;

        showDialog(heading, nodes, [
            modalButton("Назад", goBack),
            modalButton("Удалить", () => {
                void runDialog(
                    () => request(path, "DELETE"),
                    () => {
                        closeDialog();
                        void load();
                    }
                );
            }, "danger"),
        ], "small");
    }

    function showUser(user) {
        const { row } = copyable("Логин", user.login);

        showDialog(user.name, [row], [
            modalButton("Назад", closeDialog),
            modalButton("Удалить", () => {
                confirmRemoval(user, null, () => showUser(user));
            }, "danger"),
        ]);
    }

    function userCard(user, onOpen, onRemove, showProject = false) {
        const card = element("li", "admin-card");
        const open = button("", "admin-card-open", onOpen);
        const role = {
            Captain: "Капитан команды",
            Developer: user.projectId ? "Разработчик" : "Пользователь",
            QA: "Тестировщик",
        }[user.role] ?? user.role;

        open.append(
            element("span", "admin-card-name", user.name),
            element("span", "admin-card-meta", role)
        );

        if (showProject) {
            open.append(element("span", "admin-card-meta", `В проекте: ${user.projectName ?? "Нет"}`));
        }

        const remove = button("", "admin-remove", onRemove);
        remove.setAttribute("aria-label", `Действия с пользователем ${user.name}`);
        const icon = element("span", "", "×");
        icon.setAttribute("aria-hidden", "true");
        remove.append(icon);
        card.append(open, remove);

        return card;
    }

    function showProject(project) {
        const captain = project.members.find(member => member.role === "Captain");
        const members = project.members.filter(member => member.role !== "Captain");
        const nodes = [];

        function addGroup(heading, group) {
            nodes.push(element("h3", "admin-dialog-label", heading));

            const list = element("ul", "admin-grid");
            for (const member of group) {
                const user = { ...member, projectId: project.id };
                const openActions = () => showMemberActions(project, user);
                list.append(userCard(user, openActions, openActions));
            }

            nodes.push(list);
        }

        if (captain) addGroup("Капитан команды", [captain]);
        if (members.length) addGroup("Участники команды", members);

        showDialog(project.name, nodes, [modalButton("Назад", closeDialog)]);
    }

    function showMemberActions(project, user) {
        const backToProject = () => showProject(project);
        const backToMenu = () => showMemberActions(project, user);

        showDialog(user.name, [], [
            modalButton("Удалить из проекта", () => confirmRemoval(user, project, backToMenu)),
            modalButton("Удалить пользователя", () => confirmRemoval(user, null, backToMenu), "danger"),
            modalButton("Назад", backToProject),
        ], "small");
    }

    function projectCard(project) {
        const card = element("li", "admin-card admin-card--project");
        const open = button("", "admin-card-open", () => {
            showDialog(project.name, [], [modalButton("Назад", closeDialog)]);
            void runDialog(
                () => request(`${api}/projects/${encodeURIComponent(project.id)}`),
                showProject
            );
        });

        const count = project.developerCount;
        const label = `${count} ${developerWords[plural.select(count)]}`;

        open.append(
            element("span", "admin-card-name", project.name),
            element("span", "admin-card-meta", label),
            element("span", "admin-card-meta", project.description ?? "")
        );
        card.append(open);

        return card;
    }

    function listFor(panel, items, full) {
        const grid = element("ul", full ? "admin-grid admin-grid--full" : "admin-grid");
        const visibleItems = full ? items : items.slice(0, panel.limit);

        for (const item of visibleItems) {
            grid.append(panel.key === "projects"
                ? projectCard(item)
                : userCard(item, () => showUser(item),
                    () => confirmRemoval(item, null, closeDialog), panel.key === "users"));
        }

        if (full && panel.role) {
            const action = element("li", "admin-grid-action");
            action.append(button("+ Добавить пользователя", "ticket-more",
                () => showInvitation(panel.role)));
            grid.append(action);
        }

        return grid;
    }

    function render(data) {
        if (selected) {
            document.title = `${selected.title} — BugTrack`;
            content.replaceChildren(
                link("← Назад на главную", "admin-back", home),
                element("h1", "admin-list-title", selected.title),
                listFor(selected, data[selected.key], true)
            );

            if (data[selected.key].length === 0 && !selected.role) {
                content.append(element("p", "admin-empty", "Проектов пока нет."));
            }

            return;
        }

        const greeting = element("div", "admin-greeting");
        greeting.append(element("h1", "", `Приветствую, ${data.adminName}!`),
            element("p", "", "Админ"));

        const columns = element("div", "admin-columns");

        for (const panel of panels) {
            const column = element("section", "admin-column");
            const footer = element("div", "admin-column-footer");

            column.append(element("h2", "", panel.title));

            if (data[panel.key].length) {
                column.append(listFor(panel, data[panel.key], false));
            } else {
                column.append(element("p", "admin-empty", "Записей пока нет."));
            }

            footer.append(link("+ Показать ещё", "ticket-more", `${home}?view=${panel.key}`));
            column.append(footer);
            columns.append(column);
        }

        content.replaceChildren(greeting, columns);
    }

    async function load() {
        status.textContent = "Загружаем данные…";

        try {
            render(await request(`${api}/dashboard`));
            status.textContent = "";
        } catch (error) {
            content.replaceChildren();
            const retry = button("Попробовать ещё раз", "admin-back", load);
            status.replaceChildren(document.createTextNode(`${error.message} `), retry);
        }
    }

    void load();
})();