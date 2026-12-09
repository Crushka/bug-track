const chatForm = document.querySelector("#chat-input");
const messageInput = document.querySelector("#message");
const sendButton = document.querySelector("#send-btn");
const chatError = document.querySelector("#chat-send-error");
const messages = document.querySelector("#messages");
const messageTemplate = document.querySelector("#chat-message-template");
const dashboardStatus = document.querySelector("#dashboard-status");

const attachButton = document.querySelector("#attach-btn");
const fileInput = document.querySelector("#chat-files");
const clearFilesButton = document.querySelector("#clear-chat-files");
const attachmentPreview = document.querySelector("#chat-attachments");
const attachmentNames = document.querySelector("#chat-file-names");
const attachmentError = document.querySelector("#chat-file-error");

const maxFiles = 4;
const maxFileSize = 5 * 1024 * 1024;

let selectedFiles = [];
let chatRefresh;
let renderedMessageIds = "";

sendButton.disabled = true;
messageInput.disabled = true;
attachButton.disabled = true;

async function request(url, options) {
    const response = await fetch(url, { cache: "no-store", ...options });

    if (response.status === 401 || response.status === 403) {
        window.location.replace("/workspace");
        return null;
    }

    if (!response.ok) {
        const error = await response.json().catch(() => null);
        throw new Error(error?.message ?? `Ошибка сервера (${response.status}).`);
    }

    return response;
}

function renderTickets(selector, tickets, owner, emptyText) {
    const box = document.querySelector(selector);
    const moreLink = box.querySelector(".tickets-more-slot");

    if (!tickets.length) {
        const empty = document.createElement("p");
        empty.textContent = emptyText;
        box.replaceChildren(empty, moreLink);
        return;
    }

    const cards = tickets.slice(0, 3).map(({ id, name, description }) => {
        const card = document.createElement("a");
        card.className = "ticket";
        card.href = `../developer-ticket/index.html?ticketId=${encodeURIComponent(id)}`;

        const heading = document.createElement("div");
        const title = document.createElement("p");
        title.className = "ticket-name";
        title.textContent = name;

        const label = document.createElement("p");
        label.className = "ticket-owner";
        label.textContent = owner;
        heading.append(title, label);

        const descriptionSpace = document.createElement("div");
        descriptionSpace.className = "ticket-desc-space";

        const summary = document.createElement("p");
        summary.className = "ticket-desc";
        summary.textContent = description;
        descriptionSpace.append(summary);

        card.append(heading, descriptionSpace);
        return card;
    });

    box.replaceChildren(...cards, moreLink);
}

function renderSelectedFiles() {
    const names = selectedFiles.map(file => file.name).join(", ");
    attachmentPreview.hidden = selectedFiles.length === 0;
    attachmentNames.textContent = names;
    attachmentNames.title = names;
}

function isAllowedFile(file) {
    return file.size > 0
        && file.size <= maxFileSize
        && (file.type.startsWith("image/")
            || file.type === "text/plain"
            || (!file.type && /\.txt$/i.test(file.name)));
}

attachButton.addEventListener("click", () => fileInput.click());

fileInput.addEventListener("change", () => {
    const files = Array.from(fileInput.files);
    fileInput.value = "";
    if (!files.length) return;

    if (files.length > maxFiles || files.some(file => !isAllowedFile(file))) {
        attachmentError.textContent =
            "Выберите до 4 изображений или TXT-файлов размером до 5 МБ каждый.";
        return;
    }

    selectedFiles = files;
    attachmentError.textContent = "";
    renderSelectedFiles();
});

clearFilesButton.addEventListener("click", () => {
    selectedFiles = [];
    attachmentError.textContent = "";
    renderSelectedFiles();
    attachButton.focus();
});

function renderMessage({ authorName, text, isMine, attachments = [] }) {
    const row = messageTemplate.content.firstElementChild.cloneNode(true);
    row.classList.toggle("chat-message-row--incoming", !isMine);
    row.querySelector(".chat-message").classList.toggle("chat-message--outgoing", isMine);
    row.querySelector(".chat-message-author").textContent = authorName;

    const content = row.querySelector(".chat-message-text");
    content.textContent = text;
    content.hidden = !text;

    const files = row.querySelector(".chat-message-files");

    for (const attachment of attachments) {
        const item = document.createElement("li");
        const link = document.createElement("a");
        link.href = `/api/developer/chat/attachments/${encodeURIComponent(attachment.id)}`;
        link.textContent = attachment.fileName;

        item.append(link);
        files.append(item);
    }

    files.hidden = attachments.length === 0;
    return row;
}

function refreshChat() {
    if (chatRefresh) return chatRefresh;

    chatRefresh = (async () => {
        const response = await request("/api/developer/chat");
        if (!response) return;

        const history = await response.json();
        const ids = history.map(message => message.id).join(",");
        if (ids === renderedMessageIds) return;

        const atBottom =
            messages.scrollHeight - messages.clientHeight - messages.scrollTop < 24;

        messages.replaceChildren(...history.map(renderMessage));
        renderedMessageIds = ids;

        if (atBottom) messages.scrollTop = messages.scrollHeight;
    })().finally(() => {
        chatRefresh = null;
    });

    return chatRefresh;
}

function setSending(isSending) {
    sendButton.disabled = isSending;
    attachButton.disabled = isSending;
    clearFilesButton.disabled = isSending;
    messageInput.readOnly = isSending;
}

chatForm.addEventListener("submit", async event => {
    event.preventDefault();

    const text = messageInput.value.trim();
    if (sendButton.disabled || (!text && selectedFiles.length === 0)) return;

    const body = new FormData();
    body.append("text", text);

    for (const file of selectedFiles) {
        body.append("files", file);
    }

    setSending(true);
    chatError.textContent = "";

    try {
        const response = await request("/api/developer/chat", {
            method: "POST",
            body
        });
        if (!response) return;

        messageInput.value = "";
        selectedFiles = [];
        attachmentError.textContent = "";
        renderSelectedFiles();

        await chatRefresh?.catch(() => {});

        try {
            await refreshChat();
            messages.scrollTop = messages.scrollHeight;
        } catch {
            chatError.textContent = "Сообщение отправлено. Ошибка при обновлении истории чата.";
        }
    } catch (error) {
        chatError.textContent = error.message;
    } finally {
        setSending(false);
        messageInput.focus();
    }
});

messageInput.addEventListener("keydown", event => {
    if (event.key === "Enter" && !event.shiftKey && !event.isComposing) {
        event.preventDefault();
        chatForm.requestSubmit();
    }
});

async function loadDashboard() {
    const response = await request("/api/developer/dashboard");
    if (!response) return;

    const data = await response.json();
    const isCaptain = data.role === "Captain";
    const role = isCaptain ? "Капитан команды" : "Разработчик";

    document.querySelector("#developer-greeting").textContent = `Приветствую, ${data.name}!`;
    document.querySelector("#greeting-role").textContent = role;
    document.querySelector("#project-name").textContent = data.projectName;
    document.querySelector("#project-role").textContent = `Роль: ${role.toLowerCase()}`;

    const repositoryLink = document.querySelector("#dashboard-repository-link");
    const repositoryUrl = data.repositoryUrl?.trim();
    const repository = repositoryUrl && URL.canParse(repositoryUrl) ? new URL(repositoryUrl) : null;
    if (repository && ["http:", "https:"].includes(repository.protocol)) {
        repositoryLink.href = repository.href;
        repositoryLink.textContent = repositoryUrl;
        repositoryLink.hidden = false;
    }

    const chatProjectName = document.querySelector("#chat-project-name");
    chatProjectName.textContent = data.projectName;
    chatProjectName.title = data.projectName;
    document.querySelector("#developer-count").textContent =
        `Разработчиков в команде: ${data.developerCount}`;

    renderTickets(
        "#reserved-tickets",
        data.reservedTickets,
        "Зарезервировано вами",
        "У вас пока нет зарезервированных тикетов."
    );

    renderTickets(
        "#free-tickets",
        data.freeTickets,
        "Не назначен",
        "Свободных тикетов пока нет."
    );

    dashboardStatus.hidden = true;
    messageInput.disabled = false;
    sendButton.disabled = false;
    attachButton.disabled = false;

    const updateChat = () => refreshChat().catch(error => {
        chatError.textContent = error.message;
    });

    void updateChat();
    setInterval(() => {
        if (!document.hidden) void updateChat();
    }, 5000);
}

loadDashboard().catch(error => {
    dashboardStatus.textContent = `Не удалось загрузить проект. ${error.message}`;
});
