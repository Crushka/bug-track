const currentScript = document.currentScript;

const initializePanel = (mount, toggleSelector, panelSelector) => {
    const toggle = mount.querySelector(toggleSelector);
    const panel = mount.querySelector(panelSelector);

    if (!toggle || !panel) return;

    const setPanelOpen = (isOpen) => {
        panel.classList.toggle("is-open", isOpen);
        panel.setAttribute("aria-hidden", String(!isOpen));
        panel.inert = !isOpen;
        toggle.setAttribute("aria-expanded", String(isOpen));
    };

    const closePanel = () => setPanelOpen(false);

    toggle.addEventListener("click", () => {
        const isOpen = panel.classList.contains("is-open");
        setPanelOpen(!isOpen);
    });

    document.addEventListener("click", (event) => {
        const clickedInsidePanel = panel.contains(event.target);
        const clickedToggle = toggle.contains(event.target);

        if (panel.classList.contains("is-open") && !clickedInsidePanel && !clickedToggle) {
            closePanel();
        }
    });

    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape" && panel.classList.contains("is-open")) {
            closePanel();
            toggle.focus();
        }
    });
};

const setAccountIcon = (mount, iconId = "developer-icon") => {
    const button = mount.querySelector("#user-icon");
    const icons = mount.querySelector("#account-avatars")?.content;
    if (!button || !icons) return;

    const icon = icons.getElementById(iconId) || icons.getElementById("developer-icon");
    if (icon) button.replaceChildren(icon.cloneNode(true));
};

const loadSharedComponent = (mountSelector, fileName, toggleSelector, panelSelector, prepareMount) => {
    const mount = document.querySelector(mountSelector);
    if (!mount || !currentScript) return;

    const componentUrl = new URL(fileName, currentScript.src);
    componentUrl.searchParams.set("refresh", Date.now().toString());

    fetch(componentUrl, { cache: "no-store" })
        .then((response) => {
            if (!response.ok) {
                throw new Error(`Unable to load ${fileName}: ${response.status}`);
            }

            return response.text();
        })
        .then((markup) => {
            mount.innerHTML = markup;
            prepareMount?.(mount);
            initializePanel(mount, toggleSelector, panelSelector);
        })
        .catch((error) => console.error(error));
};

let notificationsRefresh = null;
const deletingNotificationIds = new Set();

const notificationDateFormat = new Intl.DateTimeFormat("ru-RU", {
    day: "2-digit",
    month: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
});

function renderNotification({ id, type, description, title, createdAt, url }, template, icons) {
    const row = template.content.firstElementChild.cloneNode(true);
    row.dataset.type = type ?? "";
    row.querySelector(".notification-description").textContent = description ?? title ?? "";

    const removeButton = row.querySelector(".notification-remove");
    removeButton.dataset.notificationId = id;
    removeButton.disabled = deletingNotificationIds.has(id);

    const iconType = type === "solutionSubmitted" ? "chatMessage" : type;
    const icon = icons.content.getElementById(`notification-icon-${iconType}`);
    if (icon) {
        const svg = icon.cloneNode(true);
        svg.removeAttribute("id");
        row.querySelector(".notification-icon").append(svg);
    }

    const time = row.querySelector("time");
    if (typeof createdAt === "string") {
        const date = new Date(createdAt);
        if (!Number.isNaN(date.getTime())) {
            time.dateTime = date.toISOString();
            time.textContent = notificationDateFormat.format(date).replace(", ", " ");
            time.hidden = false;
        }
    }

    const link = row.querySelector("a");
    if (typeof url === "string" && url.trim()) {
        try {
            const detailsUrl = new URL(url, document.baseURI);
            if (["http:", "https:"].includes(detailsUrl.protocol)) {
                link.href = detailsUrl.href;
                link.hidden = false;
            }
        } catch {
            link.hidden = true;
        }
    }

    return row;
}

function refreshNotifications() {
    notificationsRefresh ??= loadNotificationList().finally(() => {
        notificationsRefresh = null;
    });
    return notificationsRefresh;
}

async function loadNotificationList() {
    const list = document.querySelector("#notification-list");
    const badge = document.querySelector("#unread-count");
    const template = document.querySelector("#notification-card-template");
    const icons = document.querySelector("#notification-icons");

    if (!list || !template || !icons) return;

    try {
        const response = await fetch("/api/notifications", { cache: "no-store" });
        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        const { items, unreadCount } = await response.json();
        const rows = items.map(item => renderNotification(item, template, icons));
        list.replaceChildren(...(rows.length ? rows : ["Уведомлений пока нет"]));

        if (badge) {
            badge.textContent = String(unreadCount);
            badge.hidden = !Number.isInteger(unreadCount) || unreadCount <= 0;
        }
    } catch (error) {
        const status = list.querySelector(".notification-loading");
        if (status) status.textContent = "Не удалось загрузить уведомления";
        console.warn("Не удалось обновить уведомления", error);
    }
}

async function deleteNotification(button) {
    const id = button.dataset.notificationId;
    if (!id || deletingNotificationIds.has(id)) return;

    const panel = button.closest("#notification-box");
    const status = panel.querySelector("#notification-status");
    const restoreFocus = document.activeElement === button;
    deletingNotificationIds.add(id);
    button.disabled = true;
    status.textContent = "";

    try {
        const response = await fetch(`/api/notifications/${encodeURIComponent(id)}`, { method: "DELETE" });
        if (!response.ok && response.status !== 404) throw new Error(`HTTP ${response.status}`);

        await notificationsRefresh;
        await refreshNotifications();
    } catch (error) {
        status.textContent = "Не удалось удалить уведомление. Попробуйте ещё раз.";
        console.warn("Не удалось удалить уведомление", error);
    } finally {
        deletingNotificationIds.delete(id);
        const currentButton = Array.from(panel.querySelectorAll(".notification-remove"))
            .find(item => item.dataset.notificationId === id);
        if (currentButton) currentButton.disabled = false;

        if (restoreFocus && document.activeElement === document.body && !panel.inert) {
            const nextButton = currentButton ?? panel.querySelector(".notification-remove:not(:disabled)");
            (nextButton ?? document.querySelector("#notification-btn"))?.focus();
        }
    }
}

function startNotifications(mount) {
    refreshNotifications();

    mount.querySelector("#notification-btn").addEventListener("click", refreshNotifications);
    mount.querySelector("#notification-list").addEventListener("click", event => {
        const button = event.target.closest(".notification-remove");
        if (button) void deleteNotification(button);
    });

    setInterval(() => {
        if (!document.hidden) refreshNotifications();
    }, 5_000);
}

let isLoggingOut = false;

document.addEventListener("click", async (event) => {
    const logoutLink = event.target.closest?.(".account-logout");
    if(!logoutLink) return;

    event.preventDefault();
    if(isLoggingOut) return;
    isLoggingOut = true;

    try {
        const response = await fetch("/api/auth/logout", {
            method: "POST",
            credentials: "same-origin",
        });

        if(!response.ok) {
            throw new Error(`HTTP ${response.status}`);
        }

        window.location.replace("/autoriztion/autorization.html");
    } catch(error) {
        isLoggingOut = false;
        console.error("Не удалось выйти из аккаунта", error);
        alert("Не удалось выйти из аккаунта попробуйте еще раз.")
    }
});

async function copyInviteCode(text) {
    try {
        await navigator.clipboard.writeText(text);
    } catch {
        const focusedElement = document.activeElement;
        const textarea = document.createElement("textarea");
        textarea.value = text;
        textarea.readOnly = true;
        textarea.style.position = "fixed";
        textarea.style.opacity = "0";
        document.body.append(textarea);
        textarea.select();

        try {
            if (!document.execCommand("copy")) throw new Error("Clipboard is unavailable");
        } finally {
            textarea.remove();
            focusedElement?.focus({ preventScroll: true });
        }
    }
}

function enableInviteCodeCopy(button) {
    const code = button.querySelector(".invite-code-value").textContent;
    const tooltip = button.querySelector(".copy-tooltip");
    let timeout;

    button.setAttribute("aria-label", `Скопировать код приглашения ${code}`);
    button.addEventListener("click", async () => {
        let message = "Скопировано!";
        try {
            await copyInviteCode(code);
        } catch {
            message = "Не удалось скопировать";
        }

        tooltip.classList.add("is-shown");
        tooltip.textContent = message;
        clearTimeout(timeout);
        timeout = setTimeout(() => {
            tooltip.classList.remove("is-shown");
            tooltip.textContent = "";
        }, 1500);
    });
}

async function initializeUserHeader() {
    const box = document.querySelector("#user-box");
    const nameElement = document.querySelector("#user-name");
    const roleElement = document.querySelector("#user-role");
    if (!box || !nameElement || !roleElement) return;

    const optionalProfile = box.hasAttribute("data-optional-profile");
    const roles = new Map([
        ["Developer", { label: "Разработчик", icon: "developer-icon" }],
        ["Captain", { label: "Капитан команды", icon: "captain-icon" }],
        ["QA", { label: "Тестировщик", icon: "qa-icon" }],
        ["Admin", { label: "Админ", icon: "qa-icon" }]
    ]);

    try {
        const response = await fetch("/api/auth/me", { cache: "no-store" });
        if (response.status === 401) {
            if (!optionalProfile) window.location.replace("/autoriztion/autorization.html");
            return;
        }

        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        const profile = await response.json();
        const role = roles.get(profile.role);
        nameElement.textContent = profile.name;
        roleElement.textContent = role?.label ?? profile.role;

        loadSharedComponent(
            "#account-mount", "account.html", "#user-icon", "#account-manage",
            mount => setAccountIcon(mount, role?.icon)
        );
        loadSharedComponent(
            "#notifications-mount", "notifications.html",
            "#notification-btn", "#notification-box", startNotifications
        );
        box.hidden = false;
    } catch (error) {
        nameElement.textContent = "Не удалось загрузить профиль";
        roleElement.textContent = "";
        console.error(error);
    }
}

void initializeUserHeader();
