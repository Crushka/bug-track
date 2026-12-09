const ticketViewParams = new URLSearchParams(window.location.search);
const ticketViewId = ticketViewParams.get("ticketId");
const ticketViewProjectId = ticketViewParams.get("projectId")?.trim();
const ticketViewBaseUrl = ticketViewProjectId
    ? `/api/projects/${encodeURIComponent(ticketViewProjectId)}/tickets`
    : "/api/developer/tickets";
const ticketViewUrl = ticketViewId ? `${ticketViewBaseUrl}/${encodeURIComponent(ticketViewId)}` : null;
const ticketDetails = document.querySelector("#ticket-details");
const ticketLoadStatus = document.querySelector("#ticket-load-status");
const ticketReserveButton = document.querySelector("#reserve-ticket");
const ticketReleaseButton = document.querySelector("#release-ticket");
const ticketReservationStatus = document.querySelector("#ticket-reservation-status");
const ticketChipIcon = document.querySelector("#ticket-chip-icon");
const ticketDeadlineFormat = new Intl.DateTimeFormat("ru-RU", {
    day: "2-digit", month: "2-digit", year: "numeric", timeZone: "UTC",
});

if (ticketViewProjectId) {
    document.querySelector(".ticket-view").classList.add("ticket-view--qa");
    const previousPage = ticketViewParams.get("from") === "list" ? "tickets.html" : "index.html";
    const query = new URLSearchParams({ projectId: ticketViewProjectId });
    const backLink = document.querySelector(".ticket-view-back");
    backLink.href = `../project-w-r/${previousPage}?${query}`;
    if (previousPage === "tickets.html") backLink.querySelector("span").textContent = "Назад к списку";
}

function renderTicketState({ reservedByMe, canReserve, canRelease, assigneeName }) {
    if (reservedByMe) {
        ticketReservationStatus.textContent = "Баг зарезервирован вами";
    } else if (assigneeName) {
        ticketReservationStatus.textContent = `Баг зарезервирован: ${assigneeName}`;
    } else {
        ticketReservationStatus.textContent = canReserve || ticketViewProjectId
            ? "Баг не зарезервирован"
            : "Баг недоступен для резервации";
    }

    ticketReserveButton.hidden = Boolean(ticketViewProjectId) || !canReserve;
    ticketReserveButton.disabled = ticketReserveButton.hidden;
    if (ticketReleaseButton) {
        ticketReleaseButton.hidden = Boolean(ticketViewProjectId) || !canRelease;
        ticketReleaseButton.disabled = ticketReleaseButton.hidden;
    }
}

function renderTicketAttachments(attachments) {
    const images = document.querySelector("#ticket-images");
    const files = document.querySelector("#ticket-files");
    document.querySelector("#ticket-attachments-empty").hidden = attachments.length > 0;

    for (const attachment of attachments) {
        const item = document.createElement("li");
        const link = document.createElement("a");
        const fileUrl = `${ticketViewUrl}/attachments/${encodeURIComponent(attachment.id)}`;
        link.href = fileUrl;
        link.download = attachment.fileName;
        item.append(link);

        if (attachment.canPreview) {
            const image = document.createElement("img");
            image.src = `${fileUrl}?preview=true`;
            image.alt = attachment.fileName;
            image.loading = "lazy";
            link.append(image);
            images.append(item);
        } else {
            link.append(ticketChipIcon.content.cloneNode(true), attachment.fileName);
            files.append(item);
        }
    }
}

async function loadDeveloperTicket() {
    if (!ticketViewUrl) {
        ticketLoadStatus.textContent = "Выберите багтикет на странице проекта.";
        return;
    }

    try {
        const response = await fetch(ticketViewUrl, { cache: "no-store" });
        if (response.status === 401) {
            window.location.replace("/workspace");
            return;
        }
        if (response.status === 404) {
            ticketLoadStatus.textContent = "Багтикет не найден.";
            return;
        }
        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        const ticket = await response.json();
        document.querySelector("#ticket-name").textContent = ticket.name;
        document.title = `${ticket.name} — BugTrack`;
        document.querySelector("#ticket-priority").textContent = `Приоритет ${ticket.priority}`;
        document.querySelector("#ticket-description").textContent = ticket.description;

        const steps = document.querySelector("#ticket-steps");
        for (const step of ticket.reproSteps) {
            const item = document.createElement("li");
            item.append(ticketChipIcon.content.cloneNode(true), step);
            steps.append(item);
        }

        renderTicketAttachments(ticket.attachments);
        const deadline = document.querySelector("#ticket-deadline");
        deadline.dateTime = ticket.deadline;
        deadline.textContent = ticketDeadlineFormat.format(new Date(ticket.deadline));

        renderTicketState(ticket);
        ticketLoadStatus.hidden = true;
        ticketDetails.hidden = false;
    } catch (error) {
        ticketLoadStatus.textContent = "Не удалось загрузить багтикет.";
        console.error("Не удалось загрузить багтикет", error);
    }
}

async function changeTicketReservation(shouldReserve) {
    const button = shouldReserve ? ticketReserveButton : ticketReleaseButton;
    if (!ticketViewUrl || ticketViewProjectId || button.disabled) return;

    button.disabled = true;
    ticketReservationStatus.textContent = shouldReserve ? "Резервируем баг…" : "Снимаем резервацию…";

    try {
        const response = await fetch(`${ticketViewUrl}/reservation`, {
            method: shouldReserve ? "PUT" : "DELETE",
        });
        if (response.status === 401) {
            window.location.replace("/workspace");
            return;
        }
        if (response.status === 409 || response.status === 404) {
            renderTicketState({ canReserve: false });
            ticketReservationStatus.textContent = response.status === 404
                ? "Багтикет больше недоступен."
                : shouldReserve
                    ? "Баг уже занят или недоступен для резервации."
                    : "Резервацию этого багтикета сейчас нельзя снять.";
            return;
        }
        if (response.status === 403 && !shouldReserve) {
            renderTicketState({ canReserve: false });
            ticketReservationStatus.textContent = "Снять резервацию может только разработчик, за которым закреплён баг.";
            return;
        }
        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        renderTicketState({ reservedByMe: shouldReserve, canReserve: !shouldReserve, canRelease: shouldReserve });
        (shouldReserve ? ticketReleaseButton : ticketReserveButton)?.focus();
    } catch (error) {
        ticketReservationStatus.textContent = shouldReserve
            ? "Не удалось зарезервировать баг. Попробуйте ещё раз."
            : "Не удалось снять резервацию. Попробуйте ещё раз.";
        button.disabled = false;
        console.error("Не удалось изменить резервацию багтикета", error);
    }
}

ticketReserveButton.addEventListener("click", () => changeTicketReservation(true));
ticketReleaseButton?.addEventListener("click", () => changeTicketReservation(false));

void loadDeveloperTicket();
