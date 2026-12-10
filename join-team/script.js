const codeForm = document.querySelector("#code-form");
const codeInput = document.querySelector("#code");
const continueButton = document.querySelector("#continue");
const joinProjectStatus = document.querySelector("#join-project-status");

codeForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (continueButton.disabled) return;

    const inviteCode = codeInput.value.trim();
    if (!inviteCode) {
        joinProjectStatus.textContent = "Введите код приглашения.";
        codeInput.focus();
        return;
    }

    continueButton.disabled = true;
    joinProjectStatus.textContent = "Проверяем код приглашения…";

    let destination;
    try {
        const response = await fetch(codeForm.action, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ inviteCode }),
        });

        if (response.status === 404) {
            joinProjectStatus.textContent = "Проект с таким кодом не найден.";
        } else if (!response.ok) {
            joinProjectStatus.textContent = `Не удалось присоединиться к проекту (HTTP ${response.status}).`;
        } else {
            const { projectId } = await response.json();
            const id = typeof projectId === "string" ? projectId.trim() : projectId;

            if ((typeof id === "string" && id) || Number.isSafeInteger(id)) {
                destination = new URL("../main-page-develop/index.html", window.location.href);
                destination.searchParams.set("projectId", id);
            } else {
                joinProjectStatus.textContent = "Сервер не вернул ID проекта.";
            }
        }
    } catch (error) {
        joinProjectStatus.textContent = "Не удалось проверить код приглашения. Попробуйте ещё раз.";
        console.error(error);
    }

    if (destination) {
        window.location.assign(destination.href);
        return;
    }

    continueButton.disabled = false;
});
