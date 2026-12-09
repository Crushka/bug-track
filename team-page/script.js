function appendTickets(list, tickets, reservation) {
    for (const { id, name, description } of tickets) {
        const item = document.createElement("li");
        const card = document.createElement("a");
        card.className = "team-ticket";
        card.href = `../developer-ticket/index.html?ticketId=${encodeURIComponent(id)}`;

        const heading = document.createElement("div");
        const title = document.createElement("p");
        title.className = "team-ticket-title";
        title.textContent = name;
        const owner = document.createElement("p");
        owner.className = "team-ticket-owner";
        owner.textContent = reservation;
        heading.append(title, owner);

        const summary = document.createElement("p");
        summary.className = "team-ticket-description";
        summary.textContent = description;
        card.append(heading, summary);
        item.append(card);
        list.append(item);
    }
}

async function requestTeam(url, method = "GET") {
    const response = await fetch(url, { method, cache: "no-store" });
    if (response.status === 401 || response.status === 403) {
        window.location.replace("/workspace");
        return null;
    }
    return response;
}

function memberDisplayName(member) {
    return member.isSelf ? "Вы" : member.name;
}

function reservationLabel(member) {
    return member.isSelf ? "Зарезервировано вами" : `Зарезервировано: ${member.name}`;
}

function renderMember(template, member, confirmTransfer) {
    const block = template.content.firstElementChild.cloneNode(true);
    block.querySelector(".team-member-name").textContent = memberDisplayName(member);
    block.querySelector(".ticket-more").href =
        `tickets.html?member=${encodeURIComponent(member.id)}`;

    if (confirmTransfer && !member.isSelf && !member.isCaptain) {
        const button = block.querySelector(".team-transfer");
        button.hidden = false;
        button.addEventListener("click", () => confirmTransfer(member));
    }

    const list = block.querySelector(".team-ticket-grid");
    appendTickets(list, member.reservedTickets, reservationLabel(member));
    if (member.reservedTickets.length === 0) {
        const empty = document.createElement("li");
        empty.textContent = "У участника пока нет зарезервированных тикетов.";
        list.append(empty);
    }

    return block;
}

function enableLeaveButton(teamId) {
    const button = document.querySelector(".team-leave");
    const status = document.querySelector("#team-leave-status");
    button.hidden = false;
    button.disabled = false;

    button.addEventListener("click", async () => {
        if (button.disabled) return;

        button.disabled = true;
        status.textContent = "Выходим из команды…";
        try {
            const response = await requestTeam(
                `/api/teams/${encodeURIComponent(teamId)}/members/me`, "DELETE"
            );
            if (!response) return;
            if (response.status !== 204) throw new Error(`HTTP ${response.status}`);

            window.location.replace("/workspace");
        } catch {
            status.textContent = "Не удалось выйти из команды. Попробуйте ещё раз.";
            button.disabled = false;
        }
    });
}

function enableCaptainActions(teamId) {
    const teamUrl = `/api/teams/${encodeURIComponent(teamId)}`;
    const dismissButton = document.querySelector("#team-dismiss");
    const dialog = document.querySelector("#team-action-dialog");
    const form = document.querySelector("#team-action-form");
    const cancel = document.querySelector("#team-action-cancel");
    const submit = form.querySelector("[type=submit]");
    const status = document.querySelector("#team-action-status");
    let newLeaderId = null;

    function openConfirmation(member) {
        newLeaderId = member?.id ?? null;
        const title = member ? "Назначить капитаном" : "Распустить команду";
        document.querySelector("#team-action-title").textContent = title;
        document.querySelector("#team-action-description").textContent = member
            ? `Передать полномочия участнику «${member.name}»? Вы останетесь в команде разработчиком.`
            : "Команда, проект, тикеты и чат будут удалены. Распустить команду?";
        submit.textContent = title;
        status.textContent = "";
        dialog.showModal();
    }

    dismissButton.hidden = false;
    dismissButton.addEventListener("click", () => openConfirmation());
    cancel.addEventListener("click", () => dialog.close());
    dialog.addEventListener("cancel", event => {
        if (submit.disabled) event.preventDefault();
    });
    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (submit.disabled) return;

        submit.disabled = true;
        cancel.disabled = true;
        status.textContent = newLeaderId ? "Передаём полномочия…" : "Распускаем команду…";
        try {
            const response = newLeaderId
                ? await fetch(`${teamUrl}/leader`, {
                    method: "PUT",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify({ newLeaderId }),
                })
                : await fetch(teamUrl, { method: "DELETE" });

            if (response.status === 401) {
                window.location.replace("/workspace");
                return;
            }
            if (!response.ok) {
                const error = await response.json().catch(() => null);
                status.textContent = error?.message ?? (response.status === 403
                    ? "Это действие доступно капитану команды."
                    : "Не удалось выполнить действие. Попробуйте ещё раз.");
                return;
            }
            dialog.close();
            if (newLeaderId) window.location.reload();
            else window.location.replace("/workspace");
        } catch {
            status.textContent = "Не удалось связаться с сервером. Попробуйте ещё раз.";
        } finally {
            submit.disabled = false;
            cancel.disabled = false;
        }
    });

    return openConfirmation;
}

async function renderTeamPage(template) {
    const status = document.querySelector("#team-load-status");
    try {
        const response = await requestTeam("/api/teams/current");
        if (!response) return;
        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        const team = await response.json();
        const isCaptain = team.captain?.isSelf === true;
        if (isCaptain && typeof team.inviteCode === "string" && team.inviteCode) {
            const inviteButton = document.querySelector("#team-invite-code");
            inviteButton.querySelector(".invite-code-value").textContent = team.inviteCode;
            enableInviteCodeCopy(inviteButton);
            document.querySelector("#team-invite").hidden = false;
        }

        const captain = document.querySelector("#captain-member");
        captain.replaceChildren(team.captain
            ? renderMember(template, team.captain)
            : "Капитан команды отсутствует.");

        const members = document.querySelector("#team-members-list");
        const confirmTransfer = isCaptain ? enableCaptainActions(team.teamId) : null;
        members.replaceChildren(...team.members.map(member => renderMember(template, member, confirmTransfer)));
        if (team.members.length === 0) {
            members.textContent = "В команде пока нет других участников.";
        }

        if (!isCaptain) enableLeaveButton(team.teamId);
        status.textContent = "";
    } catch {
        status.textContent = "Не удалось загрузить команду.";
    }
}

const memberTemplate = document.querySelector("#team-member-template");
if (memberTemplate) void renderTeamPage(memberTemplate);

const ticketList = document.querySelector("#member-tickets");

async function renderDeveloperTickets(ticketList, isFree) {
    const backLink = document.querySelector("#tickets-back");
    backLink.href = "/main-page-develop/index.html";
    backLink.querySelector("span").textContent = "Назад на главную";

    const title = isFree ? "Свободные багтикеты" : "Зарезервированные вами тикеты";
    document.title = `${title} — BugTrack`;
    document.querySelector("#member-tickets-title").textContent = title;
    ticketList.setAttribute("aria-label", title);

    const status = document.querySelector("#member-tickets-empty");
    status.textContent = "Загрузка тикетов…";
    status.hidden = false;

    try {
        const response = await fetch("/api/developer/dashboard", { cache: "no-store" });

        if (response.status === 401 || response.status === 403) {
            window.location.replace("/workspace");
            return;
        }

        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        const dashboard = await response.json();
        const tickets = isFree ? dashboard.freeTickets : dashboard.reservedTickets;

        appendTickets(
            ticketList,
            tickets,
            isFree ? "Не назначен" : "Зарезервировано вами"
        );

        status.textContent = isFree
            ? "Свободных тикетов пока нет."
            : "У вас пока нет зарезервированных тикетов.";
        status.hidden = tickets.length > 0;
    } catch {
        status.textContent = "Не удалось загрузить тикеты.";
    }
}

async function renderTicketPage(ticketList) {
    const params = new URLSearchParams(window.location.search);
    const memberId = params.get("member");
    const isFree = params.get("scope") === "free";

    if (params.get("from") === "developer" || (!memberId && isFree)) {
        await renderDeveloperTickets(ticketList, isFree);
        return;
    }

    const status = document.querySelector("#member-tickets-empty");
    status.hidden = false;
    if (!memberId) {
        status.textContent = "Участник команды не найден.";
        return;
    }

    status.textContent = "Загрузка тикетов…";
    try {
        const response = await requestTeam(
            `/api/teams/current/members/${encodeURIComponent(memberId)}`
        );
        if (!response) return;
        if (response.status === 404) {
            status.textContent = "Участник команды не найден.";
            return;
        }
        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        const member = await response.json();
        const owner = document.querySelector("#member-tickets-owner");
        const roleSuffix = member.isCaptain ? " · Капитан команды" : "";
        owner.textContent = memberDisplayName(member) + roleSuffix;
        owner.hidden = false;

        appendTickets(ticketList, member.reservedTickets, reservationLabel(member));
        status.textContent = "У участника пока нет зарезервированных тикетов.";
        status.hidden = member.reservedTickets.length > 0;
    } catch {
        status.textContent = "Не удалось загрузить тикеты.";
    }
}

if (ticketList) void renderTicketPage(ticketList);

window.addEventListener("pageshow", event => {
    if (event.persisted) window.location.reload();
});
