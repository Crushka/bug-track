const generateInviteCode = (length = 7) => {
    const chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
    let result = "";
    const randomValues = new Uint32Array(length);
    crypto.getRandomValues(randomValues);

    for (let i = 0; i < length; i++) {
        result += chars[randomValues[i] % chars.length];
    }

    return result;
};

const initInviteCode = () => {
    const codeBox = document.querySelector("#code-input");
    const codeValue = document.querySelector("#code-value");

    if (!codeBox || !codeValue) return;

    codeValue.textContent = generateInviteCode(7);
    enableInviteCodeCopy(codeBox);
};

initInviteCode();

const createProjectForm = document.querySelector("#create-box");
const createProjectButton = document.querySelector("#continue");
const createProjectStatus = document.querySelector("#create-project-status");

createProjectForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (createProjectButton.disabled) return;

    const fields = new FormData(createProjectForm);
    const name = fields.get("name").trim();
    const description = fields.get("description").trim();
    const inviteCode = document.querySelector("#code-value").textContent.trim();

    if (name.length < 3 || name.length > 30 || !description) {
        createProjectStatus.textContent = "Введите название от 3 до 30 символов и описание проекта.";
        return;
    }

    let repositoryUrl;
    try {
        const url = new URL(fields.get("repositoryUrl").trim());
        if (url.protocol !== "https:" && url.protocol !== "http:") {
            throw new Error("Unsupported project URL protocol");
        }
        repositoryUrl = url.href;
    } catch {
        createProjectStatus.textContent = "Введите ссылку на проект, которая начинается с https:// или http://.";
        return;
    }

    createProjectButton.disabled = true;
    createProjectStatus.textContent = "Создаём проект…";

    try {
        const response = await fetch(createProjectForm.action, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ name, description, repositoryUrl, inviteCode }),
        });

        if (!response.ok) {
            createProjectStatus.textContent = `Не удалось создать проект (HTTP ${response.status}).`;
            createProjectButton.disabled = false;
            return;
        }
    } catch {
        createProjectStatus.textContent = "Не удалось связаться с сервером. Попробуйте ещё раз.";
        createProjectButton.disabled = false;
        return;
    }

    window.location.assign("../main-page-develop/index.html");
});
