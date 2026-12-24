const ticketForm = document.querySelector("#create-ticket-form");
const titleInput = document.querySelector("#ticket-title");
const descriptionInput = document.querySelector("#ticket-description");
const priorityInput = document.querySelector("#ticket-priority");
const deadlineInput = document.querySelector("#ticket-deadline");
const deadlineCaption = document.querySelector("#ticket-deadline-caption");
const stepList = document.querySelector("#ticket-step-list");
const stepInput = document.querySelector("#ticket-step");
const stepEditor = document.querySelector("#ticket-step-editor");
const openStepEditor = document.querySelector("#open-step-editor");
const fileList = document.querySelector("#ticket-file-list");
const filesInput = document.querySelector("#ticket-files");
const attachButton = document.querySelector("#attach-ticket-files");
const fileError = document.querySelector("#ticket-file-error");
const draftError = document.querySelector("#ticket-draft-error");
const chipTemplate = document.querySelector("#ticket-chip-template");
const formError = document.querySelector("#ticket-form-error");
const ticketSubmitButton = ticketForm.querySelector(".ticket-submit");
const ticketBackLink = document.querySelector(".ticket-back");
const ticketPageUrl = new URL(window.location.href);
const ticketProjectId = ticketPageUrl.searchParams.get("projectId")?.trim();
const ticketDraftKey = ticketProjectId ? `bugtrack:ticket-draft:${ticketProjectId}` : null;
const filesByChip = new WeakMap();
const maxTicketAttachments = 10;
const ticketAttachmentLimitMessage =
    `К тикету можно прикрепить не более ${maxTicketAttachments} файлов.`;

let restoredDraft = readTicketDraft();
if (ticketPageUrl.searchParams.get("new") === "1") {
    void discardTicketDraft(restoredDraft);
    restoredDraft = null;
    ticketPageUrl.searchParams.delete("new");
    window.history.replaceState(window.history.state, "", ticketPageUrl);
}

const ticketDraftId = restoredDraft?.id ?? createDraftToken();
let draftFileRevision = restoredDraft?.fileRevision ?? null;
let hasSavedTicketDraft = Boolean(restoredDraft);
let ticketSubmitted = false;

if (ticketProjectId) {
    const projectReturnUrl = new URL(ticketBackLink.href);
    projectReturnUrl.searchParams.set("projectId", ticketProjectId);
    ticketBackLink.href = projectReturnUrl.href;
    ticketForm.action = `/api/projects/${encodeURIComponent(ticketProjectId)}/tickets`;
}

function appendChip(list, name, removeLabel, onRemove) {
    const chip = chipTemplate.content.firstElementChild.cloneNode(true);
    chip.dataset.value = name;
    chip.querySelector("span").textContent = name;

    const removeButton = chip.querySelector("button");
    removeButton.setAttribute("aria-label", `${removeLabel} ${name}`);
    removeButton.addEventListener("click", () => {
        chip.remove();
        onRemove();
    });
    list.append(chip);
    return chip;
}

function appendTicketStep(name) {
    appendChip(stepList, name, "Удалить шаг", () => void saveTicketDraft());
}

function appendTicketFile(file) {
    const chip = appendChip(fileList, file.name, "Удалить файл", () => {
        if (fileList.childElementCount <= maxTicketAttachments) {
            fileError.textContent = "";

            if (formError.textContent === ticketAttachmentLimitMessage) {
                formError.textContent = "";
            }
        }

        void saveTicketDraft(true);
    });

    filesByChip.set(chip, file);
}

function getTicketSteps() {
    return Array.from(stepList.children, chip => chip.dataset.value);
}

function getTicketFiles() {
    return Array.from(fileList.children, chip => filesByChip.get(chip));
}

function createDraftToken() {
    return crypto.getRandomValues(new Uint32Array(4)).join("-");
}

function readTicketDraft() {
    if (!ticketDraftKey) return null;

    try {
        const draft = JSON.parse(localStorage.getItem(ticketDraftKey));
        return typeof draft?.id === "string" ? draft : null;
    } catch {
        return null;
    }
}

async function saveTicketDraft(filesChanged = false) {
    if (!ticketDraftKey || ticketSubmitted) return;

    const storedId = readTicketDraft()?.id;
    if (storedId ? storedId !== ticketDraftId : hasSavedTicketDraft) return;

    const files = filesChanged ? getTicketFiles() : null;
    if (files) draftFileRevision = files.length > 0 ? createDraftToken() : null;
    const fileRevision = draftFileRevision;

    try {
        localStorage.setItem(ticketDraftKey, JSON.stringify({
            id: ticketDraftId,
            title: titleInput.value,
            description: descriptionInput.value,
            priority: priorityInput.value,
            deadline: deadlineInput.value,
            steps: getTicketSteps(),
            pendingStep: stepInput.value,
            fileRevision,
        }));
        hasSavedTicketDraft = true;
        draftError.textContent = "";
    } catch {
        draftError.textContent = "Не удалось сохранить черновик в браузере.";
        return;
    }

    if (!files) return;
    try {
        await accessTicketDraftFiles("readwrite", store => fileRevision
            ? store.put({ revision: fileRevision, files }, ticketDraftId)
            : store.delete(ticketDraftId));
    } catch {
        fileError.textContent = "Не удалось сохранить вложения в черновике.";
    }
}

async function discardTicketDraft(draft) {
    if (!draft) return;

    try {
        if (readTicketDraft()?.id === draft.id) localStorage.removeItem(ticketDraftKey);
        if (draft.fileRevision) {
            await accessTicketDraftFiles("readwrite", store => store.delete(draft.id));
        }
    } catch (error) {
        console.warn("Не удалось удалить черновик багтикета", error);
    }
}

async function restoreTicketDraft(draft) {
    if (!draft) return;

    titleInput.value = draft.title ?? "";
    descriptionInput.value = draft.description ?? "";
    priorityInput.value = draft.priority ?? "";
    deadlineInput.value = draft.deadline ?? "";
    stepInput.value = draft.pendingStep ?? "";
    updateDeadlineCaption();

    if (Array.isArray(draft.steps)) draft.steps.forEach(appendTicketStep);
    if (stepInput.value) {
        stepEditor.hidden = false;
        openStepEditor.setAttribute("aria-expanded", "true");
    }

    if (!draft.fileRevision) return;
    attachButton.disabled = true;
    ticketSubmitButton.disabled = true;
    try {
        const saved = await accessTicketDraftFiles("readonly", store => store.get(draft.id));
        if (saved?.revision !== draft.fileRevision || !Array.isArray(saved.files)) {
            throw new Error("Missing draft attachments");
        }
        saved.files.forEach(appendTicketFile);
        if (fileList.childElementCount > maxTicketAttachments) {
            fileError.textContent = `${ticketAttachmentLimitMessage} Удалите лишние файлы из черновика.`;
        }
    } catch {
        fileError.textContent = "Не удалось восстановить вложения черновика.";
    } finally {
        attachButton.disabled = false;
        ticketSubmitButton.disabled = false;
    }
}

function toggleStepEditor(isOpen) {
    stepEditor.hidden = !isOpen;
    openStepEditor.setAttribute("aria-expanded", String(isOpen));
    if (isOpen) stepInput.focus();
}

function addStep() {
    const name = stepInput.value.trim();
    if (!name) return;

    appendTicketStep(name);
    stepInput.value = "";
    formError.textContent = "";
    toggleStepEditor(false);
    openStepEditor.focus();
    void saveTicketDraft();
}

openStepEditor.addEventListener("click", () => toggleStepEditor(stepEditor.hidden));
document.querySelector("#confirm-step").addEventListener("click", addStep);
stepInput.addEventListener("keydown", (event) => {
    if (event.key === "Enter" && !event.isComposing) {
        event.preventDefault();
        addStep();
    }
});

attachButton.addEventListener("click", () => filesInput.click());
filesInput.addEventListener("change", () => {
    let hasUnsupportedFiles = false;
    let hasTooManyFiles = false;
    let filesChanged = false;

    for (const file of filesInput.files) {
        const isSupported = file.type.startsWith("image/") || /\.txt$/i.test(file.name);

        if (!isSupported) {
            hasUnsupportedFiles = true;
            continue;
        }

        if (fileList.childElementCount >= maxTicketAttachments) {
            hasTooManyFiles = true;
            continue;
        }

        appendTicketFile(file);
        filesChanged = true;
    }

    const messages = [];
    if (hasUnsupportedFiles) {
        messages.push("Можно прикреплять только изображения и файлы .txt.");
    }
    if (hasTooManyFiles) {
        messages.push(ticketAttachmentLimitMessage);
    }

    fileError.textContent = messages.join(" ");
    filesInput.value = "";

    if (filesChanged) void saveTicketDraft(true);
});

function updateDeadlineMinimum() {
    deadlineInput.min = new Date().toISOString().slice(0, 10);
}

function openDeadlinePicker(event) {
    if (typeof deadlineInput.showPicker !== "function") return;
    deadlineInput.focus();

    try {
        deadlineInput.showPicker();
        event.preventDefault();
    } catch {
    }
}

updateDeadlineMinimum();
deadlineInput.addEventListener("focus", updateDeadlineMinimum);
deadlineInput.addEventListener("click", openDeadlinePicker);
deadlineInput.addEventListener("keydown", (event) => {
    if (event.key === "Enter" || event.key === " ") openDeadlinePicker(event);
});
function updateDeadlineCaption() {
    deadlineCaption.textContent = deadlineInput.value
        ? deadlineInput.value.split("-").reverse().join(".")
        : "Выбрать дедлайн";
}

deadlineInput.addEventListener("input", updateDeadlineCaption);
ticketForm.addEventListener("input", event => {
    if (event.target !== filesInput) void saveTicketDraft();
});


ticketForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (ticketSubmitButton.disabled) return;
    formError.textContent = "";
    updateDeadlineMinimum();
    if (!deadlineInput.reportValidity()) return;

    if (!ticketProjectId) {
        formError.textContent = "Откройте форму создания багтикета со страницы проекта.";
        return;
    }

    const title = titleInput.value.trim();
    const description = descriptionInput.value.trim();
    if (!title || !description) {
        formError.textContent = "Заполните название и описание бага.";
        (title ? descriptionInput : titleInput).focus();
        return;
    }

    const files = getTicketFiles();
    if (files.length > maxTicketAttachments) {
        formError.textContent = ticketAttachmentLimitMessage;
        return;
    }

    addStep();
    const steps = getTicketSteps();
    if (steps.length === 0) {
        formError.textContent = "Добавьте хотя бы один шаг воспроизведения.";
        toggleStepEditor(true);
        return;
    }

    const body = new FormData(ticketForm);
    body.set("name", title);
    body.set("description", description);
    for (const step of steps) {
        body.append("reproSteps", step);
    }
    for (const file of files) {
        body.append("files", file);
    }

    const submitLabel = ticketSubmitButton.textContent;
    ticketSubmitButton.disabled = true;
    ticketSubmitButton.textContent = "Отправляем…";

    try {
        const response = await fetch(ticketForm.action, { method: "POST", body });
        if (response.ok) {
            ticketSubmitted = true;
            await discardTicketDraft({ id: ticketDraftId, fileRevision: draftFileRevision });
            window.location.assign(ticketBackLink.href);
            return;
        }

        const error = await response.json().catch(() => null);
        formError.textContent = error?.message || `Не удалось создать багтикет (HTTP ${response.status}).`;
    } catch {
        formError.textContent = "Не удалось связаться с сервером. Попробуйте ещё раз.";
    }

    ticketSubmitButton.disabled = false;
    ticketSubmitButton.textContent = submitLabel;
});

void restoreTicketDraft(restoredDraft);
