const reservationPrompt = document.querySelector("#project-reservation-prompt");
const reservationActions = document.querySelector("#project-reservation-active");
const reserveProjectButton = document.querySelector("#reserve-project");
const leaveProjectButton = document.querySelector("#leave-project");
const reservationMessage = document.querySelector("#project-reservation-message");
const createTicketLink = document.querySelector(".project-create-ticket");
const projectStatus = document.querySelector("#project-status");
const deadlineButton = document.querySelector("#show-deadline-proposals");
const deadlineDialog = document.querySelector("#deadline-proposals");
const deadlineStatus = document.querySelector("#deadline-proposals-status");
const deadlineList = document.querySelector("#deadline-proposals-list");

const projectId = new URLSearchParams(window.location.search).get("projectId")?.trim();
const projectApiUrl = projectId ? `/api/projects/${encodeURIComponent(projectId)}` : null;
const deadlineDateFormat = new Intl.DateTimeFormat("ru-RU", {
    day: "2-digit", month: "2-digit", year: "numeric", timeZone: "UTC",
});
let deadlineProposalsLoading = false;

async function requestProject(path = "", options) {
    const response = await fetch(`${projectApiUrl}${path}`, { cache: "no-store", ...options });
    if (response.status === 401) {
        window.location.replace("/autoriztion/autorization.html");
        return null;
    }

    return response;
}

function setProjectReserved(isReserved, canReserve = true) {
    reservationPrompt.hidden = isReserved;
    reservationActions.hidden = !isReserved;
    reserveProjectButton.disabled = !canReserve;
    document.querySelector("#project-unreserved-status").textContent = canReserve
        ? "Вы не тестируете проект"
        : "Проект уже тестирует другой тестировщик";
}

function renderProject(project) {
    document.querySelector("#project-name").textContent = project.name;
    document.title = `${project.name} — BugTrack`;

    const description = document.querySelector(".project-description");
    description.textContent = project.description ?? "";
    description.hidden = !description.textContent;

    document.querySelector("#project-captain-name").textContent = project.captainName || "Капитан не указан";

    const memberTemplate = document.querySelector("#project-member-template");
    const members = Array.isArray(project.members) ? project.members : [];
    document.querySelector(".project-member-list").replaceChildren(...members.map(({ name }) => {
        const member = memberTemplate.content.firstElementChild.cloneNode(true);
        member.querySelector("span").textContent = name;
        return member;
    }));

    const repositoryLink = document.querySelector("#project-repository-link");
    const repositoryUrl = project.repositoryUrl ?? project.gitLink;
    if (typeof repositoryUrl === "string" && /^https?:\/\//i.test(repositoryUrl.trim())) {
        repositoryLink.href = repositoryUrl.trim();
        repositoryLink.textContent = repositoryUrl.trim();
        repositoryLink.hidden = false;
        document.querySelector("#project-repository-empty").hidden = true;
    }

    const ticketPreviewLimit = 6;
    const tickets = Array.isArray(project.tickets) ? project.tickets : [];
    renderProjectTicketList(tickets.slice(0, ticketPreviewLimit), projectId);

    const fullListLink = document.querySelector("#show-all-project-tickets");
    if (fullListLink) {
        fullListLink.href = `tickets.html?${new URLSearchParams({ projectId })}`;
        fullListLink.parentElement.hidden = tickets.length <= ticketPreviewLimit;
    }

    const ticketUrl = new URL(createTicketLink.href);
    ticketUrl.searchParams.set("projectId", projectId);
    ticketUrl.searchParams.set("new", "1");
    createTicketLink.href = ticketUrl.href;

    document.querySelector(".project-content").hidden = false;
    setProjectReserved(project.reservedByMe, project.canReserve !== false);
}

async function loadProject() {
    if (!projectApiUrl) {
        projectStatus.textContent = "Выберите проект на главной странице тестировщика.";
        return;
    }

    projectStatus.textContent = "Загружаем проект…";
    try {
        const response = await requestProject();
        if (!response) return;
        if (response.status === 404) {
            projectStatus.textContent = "Проект не найден.";
            return;
        }
        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        const project = await response.json();
        if (typeof project.name !== "string" || typeof project.reservedByMe !== "boolean") {
            throw new Error("Invalid project response");
        }

        renderProject(project);
        projectStatus.textContent = "";
    } catch (error) {
        projectStatus.textContent = "Не удалось загрузить проект.";
        console.error("Не удалось загрузить проект", error);
    }
}

async function changeProjectReservation(shouldReserve) {
    const button = shouldReserve ? reserveProjectButton : leaveProjectButton;
    if (button.disabled || button.closest("[hidden]")) return;

    button.disabled = true;
    deadlineButton.disabled = true;
    createTicketLink.setAttribute("aria-disabled", "true");
    reservationMessage.textContent = shouldReserve ? "Резервируем проект…" : "Снимаем резервацию…";

    try {
        const response = await requestProject("/reservation", { method: shouldReserve ? "PUT" : "DELETE" });
        if (!response) return;
        if (shouldReserve && response.status === 409) {
            reservationMessage.textContent = "Проект уже зарезервирован.";
            return;
        }
        if (!response.ok) throw new Error(`HTTP ${response.status}`);
    } catch (error) {
        reservationMessage.textContent = shouldReserve
            ? "Не удалось зарезервировать проект."
            : "Не удалось покинуть проект.";
        console.error("Не удалось изменить резервацию", error);
        return;
    } finally {
        button.disabled = false;
        deadlineButton.disabled = false;
        createTicketLink.removeAttribute("aria-disabled");
    }

    setProjectReserved(shouldReserve);
    reservationMessage.textContent = "";
    (shouldReserve ? leaveProjectButton : reserveProjectButton).focus();
}

function renderDeadlineDate(element, value) {
    const date = new Date(value ?? "");
    if (Number.isNaN(date.getTime())) {
        element.textContent = "не указан";
        return;
    }
    element.dateTime = date.toISOString().slice(0, 10);
    element.textContent = deadlineDateFormat.format(date);
}

function renderDeadlineProposal(proposal) {
    const template = document.querySelector("#deadline-proposal-template");
    const item = template.content.firstElementChild.cloneNode(true);
    item.querySelector("a").href = projectTicketUrl(projectId, proposal.ticketId);
    item.querySelector("[data-proposal-title]").textContent = proposal.ticketName;
    renderDeadlineDate(item.querySelector("[data-proposal-previous-date]"), proposal.previousDeadline);
    renderDeadlineDate(item.querySelector("[data-proposal-new-date]"), proposal.newDeadline);
    return item;
}

async function showDeadlineProposals() {
    if (reservationActions.hidden || deadlineButton.disabled) return;
    if (!deadlineDialog.open) deadlineDialog.showModal();
    if (deadlineProposalsLoading) return;

    deadlineProposalsLoading = true;
    deadlineStatus.textContent = "Загружаем предложения…";
    deadlineList.replaceChildren();

    try {
        const response = await requestProject("/deadline-proposals");
        if (!response) return;
        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        const { items } = await response.json();
        deadlineList.replaceChildren(...items.map(renderDeadlineProposal));
        deadlineStatus.textContent = items.length ? "" : "Предложений пока нет.";
    } catch (error) {
        deadlineStatus.textContent = "Не удалось загрузить предложения.";
        console.error("Не удалось загрузить предложения к дедлайну", error);
    } finally {
        deadlineProposalsLoading = false;
    }
}

function projectTicketUrl(projectId, ticketId, fromFullList = false) {
    const query = new URLSearchParams({ projectId, ticketId });
    if (fromFullList) query.set("from", "list");
    return `../developer-ticket/index.html?${query}`;
}

function renderProjectTicket({ id, name, description, assigneeName, statusText }, projectId, fromFullList) {
    const item = document.createElement("li");
    const card = document.createElement("a");
    card.className = "project-ticket";

    card.href = projectTicketUrl(projectId, id, fromFullList);

    const heading = document.createElement("div");
    const title = document.createElement("h3");
    title.textContent = name;
    const reservation = document.createElement("p");
    reservation.className = "project-ticket-owner";
    reservation.textContent = assigneeName ? `Зарезервировано: ${assigneeName}` : "Нет резервации";
    heading.append(title, reservation);

    const summary = document.createElement("p");
    summary.className = "project-ticket-description";
    summary.textContent = description;
    card.append(heading, summary);

    if (statusText) {
        const status = document.createElement("p");
        status.className = "project-ticket-status";
        status.textContent = statusText;
        card.classList.add("project-ticket--review");
        card.append(status);
    }

    item.append(card);
    return item;
}

function renderProjectTicketList(tickets, projectId, fromFullList = false) {
    document.querySelector(".project-ticket-grid").replaceChildren(
        ...tickets.map(ticket => renderProjectTicket(ticket, projectId, fromFullList))
    );
    document.querySelector("#project-tickets-empty").hidden = tickets.length > 0;
}

async function loadFullProjectTicketList() {
    const status = document.querySelector("#project-ticket-list-status");
    if (!projectApiUrl) {
        status.textContent = "Выберите проект на главной странице тестировщика.";
        return;
    }

    const back = document.querySelector("#project-ticket-list-back");
    back.href = `index.html?${new URLSearchParams({ projectId })}`;
    back.querySelector("span").textContent = "Назад к проекту";

    try {
        const response = await requestProject();
        if (!response) return;
        if (response.status === 404) {
            status.textContent = "Проект не найден.";
            return;
        }
        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        const project = await response.json();
        const title = `Багтикеты — ${project.name}`;
        document.querySelector("#project-ticket-list-title").textContent = title;
        document.title = `${title} — BugTrack`;
        renderProjectTicketList(project.tickets, projectId, true);
        status.textContent = "";
    } catch (error) {
        status.textContent = "Не удалось загрузить багтикеты.";
        console.error("Не удалось загрузить багтикеты", error);
    }
}

if (document.querySelector("#project-ticket-list-status")) {
    void loadFullProjectTicketList();
} else {
    reserveProjectButton.addEventListener("click", () => changeProjectReservation(true));
    leaveProjectButton.addEventListener("click", () => changeProjectReservation(false));
    deadlineButton.addEventListener("click", showDeadlineProposals);
    createTicketLink.addEventListener("click", (event) => {
        if (createTicketLink.getAttribute("aria-disabled") === "true") event.preventDefault();
    });

    void loadProject();
}
