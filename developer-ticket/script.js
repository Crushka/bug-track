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
const ticketEditButton = document.querySelector("#ticket-edit-button");
const ticketEditDialog = document.querySelector("#ticket-edit-dialog");
const ticketEditForm = document.querySelector("#ticket-edit-form");
const ticketEditSteps = document.querySelector("#ticket-edit-step-list");
const ticketEditAddStep = document.querySelector("#ticket-edit-add-step");
const ticketEditStepTemplate = document.querySelector("#ticket-edit-step-template");
const ticketEditFileList = document.querySelector("#ticket-edit-file-list");
const ticketEditFileInput = document.querySelector("#ticket-edit-file-input");
const ticketEditAddFiles = document.querySelector("#ticket-edit-add-files");
const ticketEditFileTemplate = document.querySelector("#ticket-edit-file-template");
const ticketEditFileFeedback = document.querySelector("#ticket-edit-file-feedback");
const attachmentsByEditRow = new WeakMap();
const localAttachmentUrls = [];
const ticketEditPreview = document.querySelector("#ticket-edit-preview");
const ticketEditError = document.querySelector("#ticket-edit-error");
const solutionSection = document.querySelector(".ticket-view-solution");
const solutionHeading = document.querySelector("#ticket-solution-heading");
const solutionButton = document.querySelector("#ticket-solution-submit");
const solutionDialog = document.querySelector("#ticket-solution-dialog");
const solutionForm = document.querySelector("#ticket-solution-form");
const solutionUrl = document.querySelector("#ticket-solution-url");
const solutionFeedback = document.querySelector("#ticket-solution-feedback");
const solutionReasonToggle = document.querySelector("#ticket-solution-reason-toggle");
const solutionReason = document.querySelector("#ticket-solution-reason");
const reviewActions = document.querySelector("#ticket-review-actions");
const reviewAccept = document.querySelector("#ticket-review-accept");
const reviewReject = document.querySelector("#ticket-review-reject");
const reviewStatus = document.querySelector("#ticket-review-status");
const rejectDialog = document.querySelector("#ticket-reject-dialog");
const rejectForm = document.querySelector("#ticket-reject-form");
const rejectReason = document.querySelector("#ticket-reject-reason");
const rejectDeadline = document.querySelector("#ticket-reject-deadline");
const rejectStatus = document.querySelector("#ticket-reject-status");
const viewDeadlineProposal = document.querySelector("#view-ticket-deadline-proposal");
const deadlineProposalDialog = document.querySelector("#ticket-deadline-proposal-dialog");
const deadlineProposalDates = document.querySelector("#ticket-deadline-proposal-dates");
const deadlineProposalReason = document.querySelector("#ticket-deadline-proposal-reason");
const deadlineDecisionActions = document.querySelector("#ticket-deadline-decision-actions");
const deadlineDecisionFeedback = document.querySelector("#ticket-deadline-decision-feedback");
const deadlineDecisionResult = document.querySelector("#ticket-deadline-decision-result");
const showDeadlineCustom = document.querySelector("#show-ticket-deadline-custom");
const deadlineCustomForm = document.querySelector("#ticket-deadline-custom-form");
const deadlineCustomDate = document.querySelector("#ticket-deadline-custom-date");
let reviewUrl = null;
let reviewPending = false;
let solutionPending = false;
let ticketEditValues = null;
let serverTicketDeadline = "";
let qaDeadlineProposal = null;
let deadlineDecisionPending = false;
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
    images.replaceChildren();
    files.replaceChildren();
    localAttachmentUrls.forEach(url => URL.revokeObjectURL(url));
    localAttachmentUrls.length = 0;

    for (const { id, fileName, canPreview, file } of attachments) {
        const item = document.createElement("li");
        const link = document.createElement("a");
        const fileUrl = file ? URL.createObjectURL(file) : `${ticketViewUrl}/attachments/${encodeURIComponent(id)}`;
        if (file) localAttachmentUrls.push(fileUrl);
        link.href = fileUrl;
        link.download = fileName;
        item.append(link);

        if (canPreview) {
            const image = document.createElement("img");
            image.src = file ? fileUrl : `${fileUrl}?preview=true`;
            image.alt = fileName;
            image.loading = "lazy";
            link.append(image);
            images.append(item);
        } else {
            link.append(ticketChipIcon.content.cloneNode(true), fileName);
            files.append(item);
        }
    }
}

function renderTicketSolution(ticket, solution) {
    const canSubmit = !ticketViewProjectId && ticket.reservedByMe
        && ["Reserved", "LeadReview", "QAReview"].includes(ticket.status);
    solutionSection.hidden = !solution && !canSubmit;
    solutionHeading.hidden = !solution;
    solutionButton.hidden = !canSubmit;
    solutionButton.textContent = solution ? "Прикрепить другое решение" : "Прикрепить решение";
    solutionButton.classList.toggle("ticket-qa-accept", !solution);
    solutionButton.classList.toggle("ticket-qa-reject", Boolean(solution));

    const link = document.querySelector("#ticket-solution-link");
    const commitUrl = URL.canParse(solution?.commitUrl) ? new URL(solution.commitUrl) : null;
    link.hidden = !commitUrl || !["http:", "https:"].includes(commitUrl.protocol);
    if (link.hidden) {
        link.removeAttribute("href");
    } else {
        link.href = commitUrl.href;
        link.textContent = solution.commitUrl;
    }

    const rejectedByQa = solution?.qaReview?.decision === "Rejected";
    const rejectedByLead = solution?.leadReview?.decision === "Rejected";
    const states = {
        LeadReview: ["pending", "В ожидании принятия решения от капитана команды"],
        QAReview: ["pending", "В ожидании принятия решения от тестировщика"],
        Closed: ["accepted", "Решение принято"],
    };
    let [state, label] = states[ticket.status] ?? ["", "Решение прикреплено"];
    let reason = "";
    if (!state && rejectedByQa) {
        [state, label, reason] = ["rejected", "Решение отклонено тестировщиком", solution.qaReview.reason];
    } else if (!state && rejectedByLead) {
        [state, label, reason] = ["rejected", "Решение отклонено капитаном команды", solution.leadReview.reason];
    }

    document.querySelector("#ticket-solution-result").hidden = !solution;
    const status = document.querySelector("#ticket-solution-status");
    status.dataset.state = state;
    status.textContent = solution ? label : "";
    solutionReason.textContent = reason ?? "";
    solutionReason.hidden = true;
    solutionReasonToggle.hidden = !reason?.trim();
    solutionReasonToggle.setAttribute("aria-expanded", "false");
}

async function submitTicketSolution(event) {
    event.preventDefault();
    if (solutionPending || solutionButton.hidden || !ticketViewUrl) return;

    const commitUrl = solutionUrl.value.trim();
    const parsedUrl = URL.canParse(commitUrl) ? new URL(commitUrl) : null;
    if (!parsedUrl || !["http:", "https:"].includes(parsedUrl.protocol)) {
        solutionFeedback.textContent = "Введите ссылку, начинающуюся с http:// или https://.";
        solutionUrl.focus();
        return;
    }

    solutionPending = true;
    const controls = solutionForm.querySelectorAll("button, input");
    controls.forEach(control => { control.disabled = true; });
    solutionFeedback.textContent = "Отправляем решение…";

    try {
        const response = await fetch(`${ticketViewUrl}/fixes`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ commitUrl }),
        });
        if (response.status === 401) {
            window.location.replace("/workspace");
            return;
        }
        if (!response.ok) {
            const error = await response.json().catch(() => null);
            if ([403, 404, 409].includes(response.status)) await loadDeveloperTicket();
            solutionFeedback.textContent = error?.message ?? "Не удалось прикрепить решение.";
            return;
        }

        solutionDialog.close();
        if (await loadDeveloperTicket()) {
            solutionHeading.focus();
        } else {
            ticketLoadStatus.textContent = "Решение отправлено. Обновите страницу, чтобы увидеть новый статус.";
        }
    } catch (error) {
        solutionFeedback.textContent = "Не удалось прикрепить решение. Попробуйте ещё раз.";
        console.error("Не удалось прикрепить решение", error);
    } finally {
        solutionPending = false;
        controls.forEach(control => { control.disabled = false; });
        if (solutionDialog.open) solutionUrl.focus();
    }
}

async function updateTicketActions(ticket, solution) {
    const isQa = Boolean(ticketViewProjectId);
    const canReviewSolution = solution?.id && ticket.status === (isQa ? "QAReview" : "LeadReview");
    if (!isQa && !canReviewSolution) return;

    const permissionUrl = isQa ? `/api/projects/${encodeURIComponent(ticketViewProjectId)}` : "/api/auth/me";
    const response = await fetch(permissionUrl, { cache: "no-store" });
    if (!response.ok) return;

    const permission = await response.json();
    const canAct = isQa ? permission.reservedByMe === true : permission.role === "Captain";
    if (!canAct) return;

    if (isQa) {
        ticketEditButton.disabled = false;
        qaDeadlineProposal = ticket.pendingDeadlineProposal;
        viewDeadlineProposal.disabled = false;
    }
    if (!canReviewSolution) return;

    const action = isQa ? "qa-review" : "lead-review";
    reviewUrl = `${ticketViewUrl}/fixes/${encodeURIComponent(solution.id)}/${action}`;
    reviewActions.hidden = false;
}

async function loadDeveloperTicket() {
    reviewUrl = null;
    reviewActions.hidden = true;
    solutionButton.hidden = true;
    ticketEditButton.disabled = true;
    qaDeadlineProposal = null;
    viewDeadlineProposal.disabled = true;
    if (!ticketViewUrl) {
        ticketLoadStatus.textContent = "Выберите багтикет на странице проекта.";
        return false;
    }

    try {
        const response = await fetch(ticketViewUrl, { cache: "no-store" });
        if (response.status === 401) {
            window.location.replace("/workspace");
            return false;
        }
        if (response.status === 404) {
            ticketDetails.hidden = true;
            ticketLoadStatus.hidden = false;
            ticketLoadStatus.textContent = "Багтикет не найден.";
            return false;
        }
        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        const ticket = await response.json();
        ticketEditValues = ticket;
        serverTicketDeadline = ticket.deadline;
        ticketEditPreview.textContent = "";
        renderTicketFields(ticket);

        renderTicketAttachments(ticket.attachments);
        renderTicketState(ticket);
        void renderCaptainDeadlineProposal(ticket);
        const solution = ticket.fixSubmissions?.[0];
        renderTicketSolution(ticket, solution);
        ticketLoadStatus.hidden = true;
        ticketDetails.hidden = false;
        try {
            await updateTicketActions(ticket, solution);
        } catch (error) {
            console.error("Не удалось проверить доступ к проверке решения", error);
        }
        return true;
    } catch (error) {
        ticketLoadStatus.hidden = false;
        ticketLoadStatus.textContent = "Не удалось загрузить багтикет.";
        console.error("Не удалось загрузить багтикет", error);
        return false;
    }
}

function renderTicketFields({ name, description, priority, deadline, reproSteps }) {
    document.querySelector("#ticket-name").textContent = name;
    document.title = `${name} — BugTrack`;
    document.querySelector("#ticket-priority").textContent = `Приоритет ${priority}`;
    document.querySelector("#ticket-description").textContent = description;

    const steps = document.querySelector("#ticket-steps");
    steps.replaceChildren();
    for (const step of reproSteps) {
        const item = document.createElement("li");
        item.append(ticketChipIcon.content.cloneNode(true), step);
        steps.append(item);
    }

    const deadlineLabel = document.querySelector("#ticket-deadline");
    deadlineLabel.dateTime = deadline;
    deadlineLabel.textContent = ticketDeadlineFormat.format(new Date(deadline));
}

function appendTicketEditStep(value = "") {
    const step = ticketEditStepTemplate.content.firstElementChild.cloneNode(true);
    const input = step.querySelector("input");
    input.value = value;
    step.querySelector("button").addEventListener("click", () => {
        const nextStep = step.nextElementSibling ?? step.previousElementSibling;
        step.remove();
        (nextStep?.querySelector("input") ?? ticketEditAddStep).focus();
        ticketEditError.textContent = "";
    });
    ticketEditSteps.append(step);
    return input;
}

function appendTicketEditAttachment(attachment) {
    const row = ticketEditFileTemplate.content.firstElementChild.cloneNode(true);
    row.querySelector("span").textContent = attachment.fileName;

    const removeButton = row.querySelector("button");
    removeButton.setAttribute("aria-label", `Удалить файл ${attachment.fileName}`);
    removeButton.addEventListener("click", () => {
        const nextRow = row.nextElementSibling ?? row.previousElementSibling;
        const nextButton = nextRow?.querySelector("button") ?? ticketEditAddFiles;
        row.remove();
        nextButton.focus();
    });

    attachmentsByEditRow.set(row, attachment);
    ticketEditFileList.append(row);
}

ticketEditButton.addEventListener("click", () => {
    if (ticketEditButton.disabled || !ticketEditValues) return;

    const { name, description, priority, deadline } = ticketEditForm.elements;
    name.value = ticketEditValues.name;
    description.value = ticketEditValues.description;
    priority.value = ticketEditValues.priority;
    deadline.value = ticketEditValues.deadline;
    const today = new Date().toISOString().slice(0, 10);
    deadline.min = serverTicketDeadline < today ? serverTicketDeadline : today;
    ticketEditSteps.replaceChildren();
    ticketEditValues.reproSteps.forEach(appendTicketEditStep);
    ticketEditFileList.replaceChildren();
    ticketEditValues.attachments.forEach(appendTicketEditAttachment);
    ticketEditFileFeedback.textContent = "";
    ticketEditError.textContent = "";
    ticketEditDialog.showModal();
});

ticketEditDialog.addEventListener("close", () => {
    if (ticketEditDialog.open) return;
    ticketEditFileList.replaceChildren();
    ticketEditFileInput.value = "";
});

ticketEditAddFiles.addEventListener("click", () => ticketEditFileInput.click());
ticketEditFileInput.addEventListener("change", () => {
    let hasUnsupportedFiles = false;
    for (const file of ticketEditFileInput.files) {
        if (!file.type.startsWith("image/") && !/\.txt$/i.test(file.name)) {
            hasUnsupportedFiles = true;
            continue;
        }

        const canPreview = /^image\/(png|jpeg|gif|webp|avif|bmp)$/i.test(file.type);
        appendTicketEditAttachment({ fileName: file.name, canPreview, file });
    }
    ticketEditFileFeedback.textContent = hasUnsupportedFiles
        ? "Можно прикреплять только изображения и файлы .txt."
        : "";
    ticketEditFileInput.value = "";
});

document.querySelector("#ticket-edit-cancel").addEventListener("click", () => ticketEditDialog.close());
ticketEditAddStep.addEventListener("click", () => {
    ticketEditError.textContent = "";
    appendTicketEditStep().focus();
});
ticketEditForm.addEventListener("input", () => { ticketEditError.textContent = ""; });
ticketEditForm.addEventListener("submit", event => {
    event.preventDefault();
    if (ticketEditButton.disabled) return;

    const { name, description, priority, deadline } = ticketEditForm.elements;
    const stepInputs = Array.from(ticketEditSteps.querySelectorAll("input"));
    const emptyField = [name, description, ...stepInputs].find(input => !input.value.trim());
    if (emptyField) {
        ticketEditError.textContent = "Заполните название, описание и каждый шаг воспроизведения.";
        emptyField.focus();
        return;
    }
    if (!stepInputs.length) {
        ticketEditError.textContent = "Добавьте хотя бы один шаг воспроизведения.";
        ticketEditAddStep.focus();
        return;
    }
    const today = new Date().toISOString().slice(0, 10);
    if (deadline.value !== serverTicketDeadline && deadline.value < today) {
        ticketEditError.textContent = "Выберите дедлайн не раньше сегодняшнего дня.";
        deadline.focus();
        return;
    }

    ticketEditValues = {
        name: name.value.trim(),
        description: description.value.trim(),
        priority: Number(priority.value),
        deadline: deadline.value,
        reproSteps: stepInputs.map(input => input.value.trim()),
        attachments: Array.from(ticketEditFileList.children, row => attachmentsByEditRow.get(row)),
    };
    renderTicketFields(ticketEditValues);
    renderTicketAttachments(ticketEditValues.attachments);
    ticketEditDialog.close();
    ticketEditPreview.textContent = "Предпросмотр правок. При обновлении страницы вернутся данные сервера.";
});

function showDeadlineDecisionFeedback(message = "") {
    deadlineDecisionFeedback.hidden = !message;
    deadlineDecisionFeedback.textContent = message;
}

async function openTicketDeadlineProposal() {
    if (viewDeadlineProposal.disabled || deadlineProposalDialog.open) return;

    deadlineDecisionResult.hidden = true;
    deadlineProposalDates.hidden = true;
    deadlineProposalReason.hidden = true;
    deadlineProposalReason.open = false;
    deadlineDecisionActions.hidden = true;
    deadlineCustomForm.hidden = true;
    deadlineCustomForm.reset();
    showDeadlineCustom.setAttribute("aria-expanded", "false");
    showDeadlineDecisionFeedback("Загружаем предложение…");
    deadlineProposalDialog.showModal();

    const loaded = await loadDeveloperTicket();
    if (!deadlineProposalDialog.open) return;
    if (!loaded || viewDeadlineProposal.disabled) {
        showDeadlineDecisionFeedback("Не удалось загрузить предложение по дедлайну.");
        return;
    }
    if (!qaDeadlineProposal) {
        showDeadlineDecisionFeedback("У этого тикета пока нет предложений по дедлайну.");
        return;
    }

    const { previousDeadline, newDeadline, reason } = qaDeadlineProposal;
    const previousDate = document.querySelector("#ticket-proposal-previous-date");
    const proposedDate = document.querySelector("#ticket-proposal-new-date");
    previousDate.dateTime = previousDeadline.slice(0, 10);
    previousDate.textContent = ticketDeadlineFormat.format(new Date(previousDeadline));
    proposedDate.dateTime = newDeadline.slice(0, 10);
    proposedDate.textContent = ticketDeadlineFormat.format(new Date(newDeadline));
    document.querySelector("#ticket-deadline-proposal-reason-text").textContent = reason ?? "";
    deadlineProposalReason.hidden = !reason?.trim();
    deadlineProposalDates.hidden = false;
    deadlineDecisionActions.hidden = false;
    showDeadlineDecisionFeedback();
}

async function submitTicketDeadlineDecision(action) {
    if (deadlineDecisionPending || !qaDeadlineProposal?.id || !ticketViewProjectId) return;

    const body = { action };
    if (action === "custom") {
        deadlineCustomDate.min = new Date().toISOString().slice(0, 10);
        if (!deadlineCustomForm.reportValidity()) return;
        body.newDeadline = `${deadlineCustomDate.value}T00:00:00Z`;
    }

    deadlineDecisionPending = true;
    const controls = deadlineProposalDialog.querySelectorAll("button, input");
    controls.forEach(control => { control.disabled = true; });
    showDeadlineDecisionFeedback("Сохраняем решение…");

    try {
        const projectUrl = `/api/projects/${encodeURIComponent(ticketViewProjectId)}`;
        const proposalId = encodeURIComponent(qaDeadlineProposal.id);
        const response = await fetch(`${projectUrl}/deadline-proposals/${proposalId}/decision`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(body),
        });
        if (response.status === 401) {
            window.location.replace("/workspace");
            return;
        }
        if (!response.ok) {
            const error = await response.json().catch(() => null);
            if ([403, 404, 409].includes(response.status)) {
                deadlineDecisionActions.hidden = true;
                deadlineCustomForm.hidden = true;
                await loadDeveloperTicket();
            }
            showDeadlineDecisionFeedback(error?.message ?? "Не удалось сохранить решение по дедлайну.");
            return;
        }

        deadlineProposalDialog.close();
        const loaded = await loadDeveloperTicket();
        deadlineDecisionResult.textContent = loaded
            ? "Решение по дедлайну сохранено."
            : "Решение сохранено. Обновите страницу, чтобы увидеть дедлайн.";
        deadlineDecisionResult.hidden = false;
        if (!viewDeadlineProposal.disabled) viewDeadlineProposal.focus();
    } catch (error) {
        showDeadlineDecisionFeedback("Не удалось сохранить решение. Попробуйте ещё раз.");
        console.error("Не удалось сохранить решение по дедлайну", error);
    } finally {
        deadlineDecisionPending = false;
        controls.forEach(control => { control.disabled = false; });
    }
}

async function submitTicketReview(accepted) {
    if (reviewPending || !reviewUrl) return;

    const body = { accepted, reason: "" };
    if (!accepted) {
        const reason = rejectReason.value.trim();
        if (!reason) {
            rejectStatus.textContent = "Укажите причину отклонения.";
            rejectReason.focus();
            return;
        }
        body.reason = reason;
        if (ticketViewProjectId) body.newDeadline = `${rejectDeadline.value}T00:00:00Z`;
    }

    reviewPending = true;
    const buttons = [reviewAccept, reviewReject, ...rejectForm.querySelectorAll("button")];
    buttons.forEach(button => { button.disabled = true; });
    const feedback = accepted ? reviewStatus : rejectStatus;
    feedback.textContent = "Сохраняем результат проверки…";

    try {
        const response = await fetch(reviewUrl, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(body),
        });
        if (response.status === 401) {
            window.location.replace("/workspace");
            return;
        }
        if (!response.ok) {
            const error = await response.json().catch(() => null);
            const message = error?.message ?? "Не удалось сохранить результат проверки.";
            if ([403, 404, 409].includes(response.status)) {
                if (rejectDialog.open) rejectDialog.close();
                await loadDeveloperTicket();
                reviewStatus.textContent = message;
            } else {
                feedback.textContent = message;
            }
            return;
        }

        if (rejectDialog.open) rejectDialog.close();
        const reloaded = await loadDeveloperTicket();
        reviewStatus.textContent = reloaded
            ? "Результат проверки сохранён."
            : "Результат сохранён. Обновите страницу, чтобы увидеть новый статус.";
        solutionHeading.focus();
    } catch (error) {
        feedback.textContent = "Не удалось сохранить результат проверки. Попробуйте ещё раз.";
        console.error("Не удалось сохранить результат проверки", error);
    } finally {
        reviewPending = false;
        buttons.forEach(button => { button.disabled = false; });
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
            solutionButton.hidden = true;
            ticketReservationStatus.textContent = response.status === 404
                ? "Багтикет больше недоступен."
                : shouldReserve
                    ? "Баг уже занят или недоступен для резервации."
                    : "Резервацию этого багтикета сейчас нельзя снять.";
            return;
        }
        if (response.status === 403 && !shouldReserve) {
            renderTicketState({ canReserve: false });
            solutionButton.hidden = true;
            ticketReservationStatus.textContent = "Снять резервацию может только разработчик, за которым закреплён баг.";
            return;
        }
        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        if (!await loadDeveloperTicket()) {
            renderTicketState({ reservedByMe: shouldReserve, canReserve: !shouldReserve, canRelease: shouldReserve });
        }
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

solutionButton.addEventListener("click", () => {
    if (solutionPending) return;
    solutionForm.reset();
    solutionFeedback.textContent = "";
    solutionDialog.showModal();
});
document.querySelector("#ticket-solution-cancel").addEventListener("click", () => solutionDialog.close());
solutionDialog.addEventListener("cancel", event => {
    if (solutionPending) event.preventDefault();
});
solutionForm.addEventListener("submit", submitTicketSolution);
solutionReasonToggle.addEventListener("click", () => {
    const expanded = solutionReason.hidden;
    solutionReason.hidden = !expanded;
    solutionReasonToggle.setAttribute("aria-expanded", String(expanded));
});

reviewAccept.addEventListener("click", () => submitTicketReview(true));
reviewReject.addEventListener("click", () => {
    if (!reviewUrl || reviewPending) return;

    const isQa = Boolean(ticketViewProjectId);
    rejectForm.reset();
    rejectStatus.textContent = "";
    reviewStatus.textContent = "";
    rejectDeadline.required = isQa;
    rejectDeadline.min = new Date().toISOString().slice(0, 10);
    document.querySelector("#ticket-reject-deadline-field").hidden = !isQa;
    rejectDialog.showModal();
    rejectReason.focus();
});
document.querySelector("#ticket-reject-cancel").addEventListener("click", () => rejectDialog.close());
rejectDialog.addEventListener("cancel", event => {
    if (reviewPending) event.preventDefault();
});
rejectForm.addEventListener("submit", event => {
    event.preventDefault();
    void submitTicketReview(false);
});

viewDeadlineProposal.addEventListener("click", openTicketDeadlineProposal);
deadlineProposalDialog.addEventListener("cancel", event => {
    if (deadlineDecisionPending) event.preventDefault();
});
deadlineDecisionActions.querySelectorAll("button[value]").forEach(button => {
    button.addEventListener("click", () => submitTicketDeadlineDecision(button.value));
});
showDeadlineCustom.addEventListener("click", () => {
    deadlineCustomForm.hidden = false;
    showDeadlineCustom.setAttribute("aria-expanded", "true");
    deadlineCustomDate.min = new Date().toISOString().slice(0, 10);
    deadlineCustomDate.focus();
    try {
        deadlineCustomDate.showPicker?.();
    } catch {
    }
});
deadlineCustomForm.addEventListener("submit", event => {
    event.preventDefault();
    void submitTicketDeadlineDecision("custom");
});

const proposeTrigger = document.querySelector("#propose-deadline-trigger");
const proposeButton = document.querySelector("#propose-deadline-button");
const appealAttempts = document.querySelector("#deadline-appeal-attempts");
const proposeDialog = document.querySelector("#propose-deadline-dialog");
const proposeForm = document.querySelector("#propose-deadline-form");
const proposeFeedback = document.querySelector("#propose-deadline-feedback");
const proposalStatus = document.querySelector("#ticket-deadline-proposal-status");
const proposeDate = proposeForm.elements.newDeadline;
const proposeDateCaption = document.querySelector("#proposed-deadline-caption");
const proposeReasonStep = document.querySelector("#proposed-deadline-reason-step");
const proposeReason = proposeForm.elements.reason;
const proposeSubmit = document.querySelector("#propose-deadline-submit");
let proposalSending = false;

function renderDeadlineAppealAttempts(remaining) {
    appealAttempts.textContent = `Осталось попыток: ${remaining}`;
    proposeButton.disabled = remaining === 0;
}

async function renderCaptainDeadlineProposal(ticket) {
    proposeTrigger.hidden = true;
    proposeButton.disabled = true;
    proposalStatus.hidden = true;
    if (ticketViewProjectId || ticket.status === "Closed") return;

    try {
        const response = await fetch("/api/auth/me", { cache: "no-store" });
        if (!response.ok || (await response.json()).role !== "Captain") return;

        renderDeadlineAppealAttempts(ticket.remainingDeadlineAppeals === 1 ? 1 : 0);
        proposeTrigger.hidden = false;
        if (ticket.pendingDeadlineProposal) {
            const date = ticketDeadlineFormat.format(new Date(ticket.pendingDeadlineProposal.newDeadline));
            proposalStatus.textContent = `Предложен дедлайн ${date}. Ожидает решения тестировщика.`;
            proposalStatus.hidden = false;
        }
    } catch (error) {
        console.error("Не удалось проверить роль пользователя", error);
    }
}

function showProposalReasonStep(showReason) {
    proposeReasonStep.hidden = !showReason;
    proposeReason.disabled = !showReason;
    proposeSubmit.textContent = showReason ? "Отправить предложение" : "Прикрепить дедлайн";
    proposeFeedback.textContent = "";
    if (showReason) proposeReason.focus();
}

proposeDate.addEventListener("input", () => {
    proposeDateCaption.textContent = proposeDate.value
        ? ticketDeadlineFormat.format(new Date(proposeDate.value))
        : "Выбрать дедлайн";
});

function openProposalDatePicker(event) {
    if (typeof proposeDate.showPicker !== "function") return;
    try {
        proposeDate.showPicker();
        event.preventDefault();
    } catch {

    }
}

proposeDate.addEventListener("click", openProposalDatePicker);
proposeDate.addEventListener("keydown", event => {
    if (event.key === "Enter" || event.key === " ") openProposalDatePicker(event);
});

proposeButton.addEventListener("click", () => {
    proposeForm.reset();
    showProposalReasonStep(false);
    proposeDateCaption.textContent = "Выбрать дедлайн";
    proposeDate.min = new Date().toISOString().slice(0, 10);
    proposeDialog.showModal();
});

document.querySelector("#propose-deadline-back").addEventListener("click", () => {
    if (proposeReasonStep.hidden) {
        proposeDialog.close();
    } else {
        showProposalReasonStep(false);
        proposeSubmit.focus();
    }
});
proposeDialog.addEventListener("cancel", event => {
    if (proposalSending) event.preventDefault();
});

proposeForm.addEventListener("submit", async event => {
    event.preventDefault();
    if (proposalSending || proposeButton.disabled) return;
    proposeDate.min = new Date().toISOString().slice(0, 10);
    if (!proposeForm.reportValidity()) return;

    if (proposeReasonStep.hidden) {
        showProposalReasonStep(true);
        return;
    }

    const reason = proposeReason.value.trim();
    if (!reason) {
        proposeFeedback.textContent = "Укажите причину переноса.";
        proposeReason.focus();
        return;
    }

    proposalSending = true;
    const buttons = proposeForm.querySelectorAll("button");
    buttons.forEach(button => { button.disabled = true; });
    proposeFeedback.textContent = "";

    try {
        const response = await fetch(ticketViewUrl + "/deadline-proposals", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
                newDeadline: proposeDate.value + "T00:00:00Z",
                reason,
            }),
        });

        if (!response.ok) {
            const error = await response.json().catch(() => null);
            if (response.status === 409) await loadDeveloperTicket();
            throw new Error(error?.message ?? "Не удалось отправить предложение.");
        }

        renderDeadlineAppealAttempts(0);
        proposeDialog.close();
        await loadDeveloperTicket();
    } catch (error) {
        proposeFeedback.textContent = error.message;
    } finally {
        proposalSending = false;
        buttons.forEach(button => { button.disabled = false; });
    }
});

void loadDeveloperTicket();
