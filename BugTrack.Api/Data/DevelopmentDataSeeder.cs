using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.AspNetCore.Identity;

namespace BugTrack.Api.Data;

public static class DevelopmentDataSeeder
{
    public static void SeedDeveloperTeam(
        ApplicationDbContext db,
        IPasswordHasher<User> passwordHasher,
        string testPassword)
    {
        const string inviteCode = "SANDBOX-DEV-01";

        if (db.Teams.Any(team => team.InviteCode == inviteCode))
            return;

        var accounts = new[]
        {
            (Login: "test-captain", Name: "Анна Смирнова"),
            (Login: "test-dev-1", Name: "Иван Петров"),
            (Login: "test-dev-2", Name: "Мария Орлова"),
            (Login: "test-dev-3", Name: "Павел Соколов")
        };

        var logins = accounts.Select(account => account.Login).ToArray();
        if (db.Users.Any(user => logins.Contains(user.Login)))
        {
            throw new InvalidOperationException(
                "Один из тестовых логинов уже занят. Проверь аккаунты перед созданием команды.");
        }

        var qa = db.QAs.Single(user => user.Login == "test-qa");

        var developers = accounts.Select(account =>
        {
            var developer = new Developer
            {
                Login = account.Login,
                Name = account.Name,
                PasswordHash = ""
            };

            developer.PasswordHash = passwordHasher.HashPassword(developer, testPassword);
            return developer;
        }).ToArray();

        var captain = developers[0];
        var project = new Project
        {
            Name = "BugTrack Sandbox",
            Description = "Тестовый проект для проверки страницы разработчика.",
            Tester = qa
        };

        var team = new Team
        {
            InviteCode = inviteCode,
            Project = project,
            Leader = captain,
            Members = developers.Skip(1).ToList()
        };

        db.Teams.Add(team);
        db.Chats.Add(new Chat { Team = team });

        var deadline = DateTime.UtcNow.AddDays(7);

        AddTicket("Сбрасывается фильтр",
            "После возврата к списку тикетов сбрасывается выбранный фильтр.");
        AddTicket("Не копируется код приглашения",
            "Кнопка копирования не помещает код приглашения в буфер.");
        AddTicket("Обрезается название тикета",
            "Длинное название не помещается в карточку.");
        AddTicket("Дата отображается на день раньше",
            "В карточке тикета показывается дата на день раньше ожидаемой.");

        AddTicket("Дублируется сообщение",
            "Двойное нажатие отправляет одинаковое сообщение дважды.", captain);
        AddTicket("Пропадает описание",
            "После сохранения правок описание тикета становится пустым.", developers[1]);
        AddTicket("Не обновляется счётчик",
            "После просмотра уведомления счётчик не уменьшается.", developers[2]);
        AddTicket("Теряется черновик",
            "Текст сообщения очищается после перехода на другую страницу.", developers[3]);

        db.SaveChanges();

        void AddTicket(string name, string description, Developer? assignee = null)
        {
            var ticket = new Ticket
            {
                Name = name,
                Description = description,
                Priority = Priority.Medium,
                Status = assignee is null ? TicketStatus.Open : TicketStatus.Reserved,
                Deadline = deadline,
                Project = project,
                Author = qa
            };

            if (assignee is not null)
            {
                ticket.Reservation = new Reservation
                {
                    Assignee = assignee,
                    AssignedBy = captain
                };
            }

            db.Tickets.Add(ticket);
        }
    }
}