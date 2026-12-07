const developerCountFormat = new Intl.PluralRules("ru");
const developerWordForms = {
    one: "разработчик",
    few: "разработчика",
    many: "разработчиков",
    other: "разработчиков",
};

function renderQaProject({ id, name, description, developerCount }) {
    if (typeof id !== "string" || !id.trim() || typeof name !== "string") {
        throw new Error("Invalid project");
    }

    const card = document.createElement("li");
    card.className = "qa-project-card qa-project-card--linked";

    const link = document.createElement("a");
    link.className = "qa-project-link";
    const projectUrl = new URL("../project-w-r/index.html", window.location.href);
    projectUrl.searchParams.set("projectId", id);
    link.href = projectUrl.href;

    const heading = document.createElement("div");
    const title = document.createElement("h3");
    title.textContent = name;
    heading.append(title);

    if (Number.isInteger(developerCount) && developerCount >= 0) {
        const developers = document.createElement("p");
        const word = developerWordForms[developerCountFormat.select(developerCount)];
        developers.textContent = `${developerCount} ${word}`;
        heading.append(developers);
    }

    const summary = document.createElement("p");
    summary.textContent = description ?? "";
    link.append(heading, summary);
    card.append(link);
    return card;
}

function initQaProjectList(section, scope, limit = Infinity) {
    const grid = section.querySelector(".qa-project-grid");
    const status = section.querySelector(".qa-projects-status");
    const actions = section.querySelector(".qa-projects-actions");
    const moreLink = actions.querySelector(".qa-projects-more");
    const retryButton = actions.querySelector(".qa-projects-retry");

    async function loadProjects() {
        actions.hidden = true;
        retryButton.hidden = true;
        status.textContent = "Загружаем проекты…";

        const query = new URLSearchParams({ scope });
        try {
            const response = await fetch(`/api/projects?${query}`, { cache: "no-store" });

            if (response.status === 401) {
                window.location.replace("/autoriztion/autorization.html");
                return;
            }
            if (!response.ok) throw new Error(`HTTP ${response.status}`);

            const { items } = await response.json();
            if (!Array.isArray(items)) {
                throw new Error("Invalid projects response");
            }

            grid.replaceChildren(...items.slice(0, limit).map(renderQaProject));
            status.textContent = items.length > 0 ? "" : "Проектов пока нет.";

            if (moreLink) {
                moreLink.hidden = items.length <= limit;
                actions.hidden = moreLink.hidden;
            }
        } catch (error) {
            status.textContent = "Не удалось загрузить проекты.";
            retryButton.hidden = false;
            actions.hidden = false;
            console.error("Не удалось загрузить проекты", error);
        }
    }

    retryButton.addEventListener("click", loadProjects);
    void loadProjects();
}

document.querySelectorAll("[data-project-scope]").forEach(section => {
    const { projectScope, projectLimit } = section.dataset;
    initQaProjectList(section, projectScope, Number(projectLimit));
});

const qaFullProjectList = document.querySelector("#qa-full-projects");
if (qaFullProjectList) {
    const scope = new URLSearchParams(window.location.search).get("scope") ?? "testing";
    const titles = new Map([
        ["testing", "Все проекты, которые вы тестируете"],
        ["available", "Все проекты без тестировщика"],
    ]);
    const title = titles.get(scope);

    if (title) {
        document.querySelector("#qa-full-projects-title").textContent = title;
        document.title = `${title} — BugTrack`;
        initQaProjectList(qaFullProjectList, scope);
    } else {
        qaFullProjectList.querySelector(".qa-projects-status").textContent = "Выберите список на главной странице.";
    }
}
