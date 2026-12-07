# Details

Date : 2026-12-03 21:37:47

Directory e:\\bugtrack-front

Total : 93 files,  7572 codes, 12 comments, 1668 blanks, all 9252 lines

[Summary](results.md) / Details / [Diff Summary](diff.md) / [Diff Details](diff-details.md)

## Files
| filename | language | code | comment | blank | total |
| :--- | :--- | ---: | ---: | ---: | ---: |
| [BugTrack.Api/BugTrack.Api.csproj](/BugTrack.Api/BugTrack.Api.csproj) | MSBuild | 61 | 0 | 5 | 66 |
| [BugTrack.Api/BugTrack.Api.http](/BugTrack.Api/BugTrack.Api.http) | HTTP | 3 | 1 | 3 | 7 |
| [BugTrack.Api/Controllers/AuthController.cs](/BugTrack.Api/Controllers/AuthController.cs) | C# | 33 | 0 | 7 | 40 |
| [BugTrack.Api/Controllers/CurrentUserControlle.cs](/BugTrack.Api/Controllers/CurrentUserControlle.cs) | C# | 22 | 0 | 5 | 27 |
| [BugTrack.Api/Controllers/WorkspaceController.cs](/BugTrack.Api/Controllers/WorkspaceController.cs) | C# | 104 | 0 | 20 | 124 |
| [BugTrack.Api/Data/ApplicationDbContext.cs](/BugTrack.Api/Data/ApplicationDbContext.cs) | C# | 28 | 0 | 7 | 35 |
| [BugTrack.Api/Data/Configurations/AttachmentConfiguration.cs](/BugTrack.Api/Data/Configurations/AttachmentConfiguration.cs) | C# | 21 | 0 | 2 | 23 |
| [BugTrack.Api/Data/Configurations/ChatConfiguration.cs](/BugTrack.Api/Data/Configurations/ChatConfiguration.cs) | C# | 20 | 0 | 3 | 23 |
| [BugTrack.Api/Data/Configurations/DeadlineChangeRequestConfiguration.cs](/BugTrack.Api/Data/Configurations/DeadlineChangeRequestConfiguration.cs) | C# | 24 | 0 | 5 | 29 |
| [BugTrack.Api/Data/Configurations/DeveloperConfiguration.cs](/BugTrack.Api/Data/Configurations/DeveloperConfiguration.cs) | C# | 20 | 0 | 3 | 23 |
| [BugTrack.Api/Data/Configurations/FixReviewConfiguration.cs](/BugTrack.Api/Data/Configurations/FixReviewConfiguration.cs) | C# | 21 | 0 | 5 | 26 |
| [BugTrack.Api/Data/Configurations/FixSubmissionConfiguration.cs](/BugTrack.Api/Data/Configurations/FixSubmissionConfiguration.cs) | C# | 20 | 0 | 3 | 23 |
| [BugTrack.Api/Data/Configurations/LeadReviewConfiguration.cs](/BugTrack.Api/Data/Configurations/LeadReviewConfiguration.cs) | C# | 16 | 0 | 3 | 19 |
| [BugTrack.Api/Data/Configurations/MessageConfiguration.cs](/BugTrack.Api/Data/Configurations/MessageConfiguration.cs) | C# | 19 | 0 | 3 | 22 |
| [BugTrack.Api/Data/Configurations/NotificationConfiguration.cs](/BugTrack.Api/Data/Configurations/NotificationConfiguration.cs) | C# | 20 | 0 | 4 | 24 |
| [BugTrack.Api/Data/Configurations/ProjectConfiguration.cs](/BugTrack.Api/Data/Configurations/ProjectConfiguration.cs) | C# | 15 | 0 | 2 | 17 |
| [BugTrack.Api/Data/Configurations/QAConfiguration.cs](/BugTrack.Api/Data/Configurations/QAConfiguration.cs) | C# | 20 | 0 | 3 | 23 |
| [BugTrack.Api/Data/Configurations/QAReviewConfiguration.cs](/BugTrack.Api/Data/Configurations/QAReviewConfiguration.cs) | C# | 16 | 0 | 2 | 18 |
| [BugTrack.Api/Data/Configurations/ReservationConfiguration.cs](/BugTrack.Api/Data/Configurations/ReservationConfiguration.cs) | C# | 17 | 0 | 4 | 21 |
| [BugTrack.Api/Data/Configurations/TeamConfiguration.cs](/BugTrack.Api/Data/Configurations/TeamConfiguration.cs) | C# | 25 | 0 | 5 | 30 |
| [BugTrack.Api/Data/Configurations/TicketConfiguration.cs](/BugTrack.Api/Data/Configurations/TicketConfiguration.cs) | C# | 24 | 0 | 5 | 29 |
| [BugTrack.Api/Data/Configurations/UserConfiguration.cs](/BugTrack.Api/Data/Configurations/UserConfiguration.cs) | C# | 15 | 0 | 3 | 18 |
| [BugTrack.Api/Data/DevelopmentDataSeeder.cs](/BugTrack.Api/Data/DevelopmentDataSeeder.cs) | C# | 97 | 0 | 18 | 115 |
| [BugTrack.Api/Entities/Attachment.cs](/BugTrack.Api/Entities/Attachment.cs) | C# | 16 | 0 | 12 | 28 |
| [BugTrack.Api/Entities/Chat.cs](/BugTrack.Api/Entities/Chat.cs) | C# | 9 | 0 | 4 | 13 |
| [BugTrack.Api/Entities/DeadlineChangeRequest.cs](/BugTrack.Api/Entities/DeadlineChangeRequest.cs) | C# | 19 | 0 | 14 | 33 |
| [BugTrack.Api/Entities/Developer.cs](/BugTrack.Api/Entities/Developer.cs) | C# | 11 | 0 | 5 | 16 |
| [BugTrack.Api/Entities/Enums/NotificationType.cs](/BugTrack.Api/Entities/Enums/NotificationType.cs) | C# | 10 | 0 | 1 | 11 |
| [BugTrack.Api/Entities/Enums/Priority.cs](/BugTrack.Api/Entities/Enums/Priority.cs) | C# | 9 | 0 | 1 | 10 |
| [BugTrack.Api/Entities/Enums/RequestStatus.cs](/BugTrack.Api/Entities/Enums/RequestStatus.cs) | C# | 7 | 0 | 1 | 8 |
| [BugTrack.Api/Entities/Enums/ReviewDecision.cs](/BugTrack.Api/Entities/Enums/ReviewDecision.cs) | C# | 7 | 0 | 1 | 8 |
| [BugTrack.Api/Entities/Enums/TicketStatus.cs](/BugTrack.Api/Entities/Enums/TicketStatus.cs) | C# | 9 | 0 | 1 | 10 |
| [BugTrack.Api/Entities/FixReview.cs](/BugTrack.Api/Entities/FixReview.cs) | C# | 12 | 0 | 7 | 19 |
| [BugTrack.Api/Entities/FixSubmission.cs](/BugTrack.Api/Entities/FixSubmission.cs) | C# | 16 | 0 | 10 | 26 |
| [BugTrack.Api/Entities/LeadReview.cs](/BugTrack.Api/Entities/LeadReview.cs) | C# | 6 | 0 | 2 | 8 |
| [BugTrack.Api/Entities/Message.cs](/BugTrack.Api/Entities/Message.cs) | C# | 13 | 0 | 8 | 21 |
| [BugTrack.Api/Entities/Notification.cs](/BugTrack.Api/Entities/Notification.cs) | C# | 14 | 0 | 10 | 24 |
| [BugTrack.Api/Entities/Project.cs](/BugTrack.Api/Entities/Project.cs) | C# | 13 | 0 | 8 | 21 |
| [BugTrack.Api/Entities/QA.cs](/BugTrack.Api/Entities/QA.cs) | C# | 8 | 0 | 2 | 10 |
| [BugTrack.Api/Entities/QAReview.cs](/BugTrack.Api/Entities/QAReview.cs) | C# | 6 | 0 | 2 | 8 |
| [BugTrack.Api/Entities/Reservation.cs](/BugTrack.Api/Entities/Reservation.cs) | C# | 13 | 0 | 9 | 22 |
| [BugTrack.Api/Entities/Team.cs](/BugTrack.Api/Entities/Team.cs) | C# | 13 | 0 | 8 | 21 |
| [BugTrack.Api/Entities/Ticket.cs](/BugTrack.Api/Entities/Ticket.cs) | C# | 21 | 0 | 15 | 36 |
| [BugTrack.Api/Entities/User.cs](/BugTrack.Api/Entities/User.cs) | C# | 8 | 0 | 4 | 12 |
| [BugTrack.Api/Migrations/20261123074200\_InitialCreate.Designer.cs](/BugTrack.Api/Migrations/20261123074200_InitialCreate.Designer.cs) | C# | 568 | 2 | 210 | 780 |
| [BugTrack.Api/Migrations/20261123074200\_InitialCreate.cs](/BugTrack.Api/Migrations/20261123074200_InitialCreate.cs) | C# | 514 | 3 | 74 | 591 |
| [BugTrack.Api/Migrations/20261201123248\_PersistChatAttachments.Designer.cs](/BugTrack.Api/Migrations/20261201123248_PersistChatAttachments.Designer.cs) | C# | 570 | 2 | 211 | 783 |
| [BugTrack.Api/Migrations/20261201123248\_PersistChatAttachments.cs](/BugTrack.Api/Migrations/20261201123248_PersistChatAttachments.cs) | C# | 22 | 3 | 4 | 29 |
| [BugTrack.Api/Migrations/ApplicationDbContextModelSnapshot.cs](/BugTrack.Api/Migrations/ApplicationDbContextModelSnapshot.cs) | C# | 568 | 1 | 211 | 780 |
| [BugTrack.Api/Program.cs](/BugTrack.Api/Program.cs) | C# | 70 | 0 | 14 | 84 |
| [BugTrack.Api/Properties/launchSettings.json](/BugTrack.Api/Properties/launchSettings.json) | JSON | 23 | 0 | 1 | 24 |
| [BugTrack.Api/Services/DeveloperDashboardService.cs](/BugTrack.Api/Services/DeveloperDashboardService.cs) | C# | 45 | 0 | 9 | 54 |
| [BugTrack.Api/Services/LoginService.cs](/BugTrack.Api/Services/LoginService.cs) | C# | 33 | 0 | 6 | 39 |
| [BugTrack.Api/Services/TeamChatService.cs](/BugTrack.Api/Services/TeamChatService.cs) | C# | 118 | 0 | 22 | 140 |
| [BugTrack.Api/Services/UserProfileService.cs](/BugTrack.Api/Services/UserProfileService.cs) | C# | 42 | 0 | 6 | 48 |
| [BugTrack.Api/appsettings.Development.json](/BugTrack.Api/appsettings.Development.json) | JSON | 12 | 0 | 1 | 13 |
| [BugTrack.Api/appsettings.json](/BugTrack.Api/appsettings.json) | JSON | 12 | 0 | 1 | 13 |
| [README.md](/README.md) | Markdown | 2 | 0 | 1 | 3 |
| [account.html](/account.html) | HTML | 30 | 0 | 5 | 35 |
| [autoriztion/autorization.css](/autoriztion/autorization.css) | PostCSS | 182 | 0 | 31 | 213 |
| [autoriztion/autorization.html](/autoriztion/autorization.html) | HTML | 45 | 0 | 4 | 49 |
| [autoriztion/autorization.js](/autoriztion/autorization.js) | JavaScript | 35 | 0 | 7 | 42 |
| [create-team/index.html](/create-team/index.html) | HTML | 65 | 0 | 3 | 68 |
| [create-team/script.js](/create-team/script.js) | JavaScript | 94 | 0 | 20 | 114 |
| [create-team/style.css](/create-team/style.css) | PostCSS | 145 | 0 | 18 | 163 |
| [create-ticket/draft-files.js](/create-ticket/draft-files.js) | JavaScript | 23 | 0 | 4 | 27 |
| [create-ticket/index.html](/create-ticket/index.html) | HTML | 115 | 0 | 11 | 126 |
| [create-ticket/script.js](/create-ticket/script.js) | JavaScript | 263 | 0 | 45 | 308 |
| [create-ticket/style.css](/create-ticket/style.css) | PostCSS | 261 | 0 | 44 | 305 |
| [join-team/index.html](/join-team/index.html) | HTML | 55 | 0 | 2 | 57 |
| [join-team/script.js](/join-team/script.js) | JavaScript | 46 | 0 | 9 | 55 |
| [join-team/style.css](/join-team/style.css) | PostCSS | 78 | 0 | 13 | 91 |
| [main-page-QA/index.html](/main-page-QA/index.html) | HTML | 72 | 0 | 5 | 77 |
| [main-page-QA/projects.html](/main-page-QA/projects.html) | HTML | 50 | 0 | 3 | 53 |
| [main-page-QA/script.js](/main-page-QA/script.js) | JavaScript | 92 | 0 | 18 | 110 |
| [main-page-QA/style.css](/main-page-QA/style.css) | PostCSS | 163 | 0 | 34 | 197 |
| [main-page-develop/index.html](/main-page-develop/index.html) | HTML | 139 | 0 | 1 | 140 |
| [main-page-develop/script.js](/main-page-develop/script.js) | JavaScript | 226 | 0 | 59 | 285 |
| [main-page-develop/style.css](/main-page-develop/style.css) | PostCSS | 328 | 0 | 54 | 382 |
| [main-page-w-team/index.html](/main-page-w-team/index.html) | HTML | 37 | 0 | 2 | 39 |
| [main-page-w-team/script.js](/main-page-w-team/script.js) | JavaScript | 0 | 0 | 1 | 1 |
| [main-page-w-team/style.css](/main-page-w-team/style.css) | PostCSS | 38 | 0 | 8 | 46 |
| [main-style.css](/main-style.css) | PostCSS | 265 | 0 | 37 | 302 |
| [main\_script.js](/main_script.js) | JavaScript | 183 | 0 | 44 | 227 |
| [notifications.html](/notifications.html) | HTML | 37 | 0 | 4 | 41 |
| [project-w-r/demo-tickets.js](/project-w-r/demo-tickets.js) | JavaScript | 12 | 0 | 3 | 15 |
| [project-w-r/index.html](/project-w-r/index.html) | HTML | 120 | 0 | 13 | 133 |
| [project-w-r/script.js](/project-w-r/script.js) | JavaScript | 189 | 0 | 37 | 226 |
| [project-w-r/style.css](/project-w-r/style.css) | PostCSS | 273 | 0 | 50 | 323 |
| [team-page/index.html](/team-page/index.html) | HTML | 73 | 0 | 6 | 79 |
| [team-page/script.js](/team-page/script.js) | JavaScript | 133 | 0 | 25 | 158 |
| [team-page/style.css](/team-page/style.css) | PostCSS | 159 | 0 | 29 | 188 |
| [team-page/tickets.html](/team-page/tickets.html) | HTML | 46 | 0 | 3 | 49 |

[Summary](results.md) / Details / [Diff Summary](diff.md) / [Diff Details](diff-details.md)