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

const setAccountIcon = (mount) => {
    const button = mount.querySelector("#user-icon");
    const icons = mount.querySelector("#account-avatars")?.content;
    if (!button || !icons) return;

    const defaultIconId = "developer-icon";
    const iconId = mount.dataset.accountIcon || defaultIconId;
    const icon = icons.getElementById(iconId) || icons.getElementById(defaultIconId);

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

let notificationsLoading = false;

const notificationDateFormat = new Intl.DateTimeFormat("ru-RU", {
    day: "2-digit",
    month: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
});

function renderNotification({ type, description, title, createdAt, readAt, url }, template, icons) {
    const row = template.content.firstElementChild.cloneNode(true);
    row.dataset.type = type ?? "";
    row.toggleAttribute("data-unread", readAt === null);
    row.querySelector(".notification-description").textContent = description ?? title ?? "";

    const icon = icons.content.getElementById(`notification-icon-${type}`);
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

async function refreshNotifications() {
    const panel = document.querySelector("#notification-box");
    const badge = document.querySelector("#unread-count");
    const template = document.querySelector("#notification-card-template");
    const icons = document.querySelector("#notification-icons");

    if (!panel || !template || !icons || notificationsLoading) return;
    notificationsLoading = true;

    try {
        const response = await fetch("/api/notifications", { cache: "no-store" });
        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        const { items, unreadCount } = await response.json();
        const rows = items.map(item => renderNotification(item, template, icons));
        panel.replaceChildren(...(rows.length ? rows : ["Уведомлений пока нет"]));

        if (badge) {
            badge.textContent = String(unreadCount);
            badge.hidden = !Number.isInteger(unreadCount) || unreadCount <= 0;
        }
    } catch (error) {
        const status = panel.querySelector(".notification-loading");
        if (status) status.textContent = "Не удалось загрузить уведомления";
        console.warn("Не удалось обновить уведомления", error);
    } finally {
        notificationsLoading = false;
    }
}

function startNotifications(mount) {
    refreshNotifications();

    mount.querySelector("#notification-btn").addEventListener("click", refreshNotifications);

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

async function loadUserProfile() {
    const nameElement = document.querySelector("#user-name");
    const roleElement = document.querySelector("#user-role");

    if (!nameElement || !roleElement) {
        return;
    }

    const roleNames = new Map([
        ["Developer", "Разработчик"],
        ["QA", "Тестировщик"]
    ]);

    try {
        const response = await fetch("/api/auth/me", { cache: "no-store" });

        if (response.status === 401) {
            window.location.replace("/autoriztion/autorization.html");
            return;
        }

        if (!response.ok) {
            throw new Error(`HTTP ${response.status}`);
        }

        const profile = await response.json();
        nameElement.textContent = profile.name;
        roleElement.textContent = roleNames.get(profile.role) ?? profile.role;
    } catch {
        nameElement.textContent = "Не удалось загрузить профиль";
        roleElement.textContent = "";
    }
}

loadUserProfile();
loadSharedComponent("#account-mount", "account.html", "#user-icon", "#account-manage", setAccountIcon);
loadSharedComponent("#notifications-mount", "notifications.html", "#notification-btn", "#notification-box", startNotifications);