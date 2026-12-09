# Diff Details

Date : 2026-12-09 00:52:37

Directory e:\\bugtrack-front

Total : 49 files,  3079 codes, 10 comments, 789 blanks, all 3878 lines

[Summary](results.md) / [Details](details.md) / [Diff Summary](diff.md) / Diff Details

## Files
| filename | language | code | comment | blank | total |
| :--- | :--- | ---: | ---: | ---: | ---: |
| [BugTrack.Api/BugTrack.Api.csproj](/BugTrack.Api/BugTrack.Api.csproj) | MSBuild | 12 | 0 | 0 | 12 |
| [BugTrack.Api/Controllers/AuthController.cs](/BugTrack.Api/Controllers/AuthController.cs) | C# | 7 | 0 | 1 | 8 |
| [BugTrack.Api/Controllers/DeveloperTicketsController.cs](/BugTrack.Api/Controllers/DeveloperTicketsController.cs) | C# | 45 | 0 | 8 | 53 |
| [BugTrack.Api/Controllers/NotificationsController.cs](/BugTrack.Api/Controllers/NotificationsController.cs) | C# | 23 | 0 | 4 | 27 |
| [BugTrack.Api/Controllers/ProjectTicketsController.cs](/BugTrack.Api/Controllers/ProjectTicketsController.cs) | C# | 63 | 0 | 12 | 75 |
| [BugTrack.Api/Controllers/ProjectsController.cs](/BugTrack.Api/Controllers/ProjectsController.cs) | C# | 139 | 0 | 27 | 166 |
| [BugTrack.Api/Controllers/TeamsController.cs](/BugTrack.Api/Controllers/TeamsController.cs) | C# | 50 | 0 | 12 | 62 |
| [BugTrack.Api/DTOs/Projects/DeadlineProposalsResponse.cs](/BugTrack.Api/DTOs/Projects/DeadlineProposalsResponse.cs) | C# | 4 | 0 | 2 | 6 |
| [BugTrack.Api/DTOs/Projects/ProjectDetailsResponse.cs](/BugTrack.Api/DTOs/Projects/ProjectDetailsResponse.cs) | C# | 13 | 0 | 4 | 17 |
| [BugTrack.Api/DTOs/Projects/ProjectListResponse.cs](/BugTrack.Api/DTOs/Projects/ProjectListResponse.cs) | C# | 4 | 0 | 2 | 6 |
| [BugTrack.Api/DTOs/Teams/TeamOverviewResponse.cs](/BugTrack.Api/DTOs/Teams/TeamOverviewResponse.cs) | C# | 14 | 0 | 5 | 19 |
| [BugTrack.Api/DTOs/Tickets/CreateTicketRequest.cs](/BugTrack.Api/DTOs/Tickets/CreateTicketRequest.cs) | C# | 17 | 0 | 7 | 24 |
| [BugTrack.Api/Data/Configurations/ReservationConfiguration.cs](/BugTrack.Api/Data/Configurations/ReservationConfiguration.cs) | C# | 1 | 0 | -1 | 0 |
| [BugTrack.Api/Data/DevelopmentDataSeeder.cs](/BugTrack.Api/Data/DevelopmentDataSeeder.cs) | C# | 34 | 0 | 5 | 39 |
| [BugTrack.Api/Data/TeamMembershipLocks.cs](/BugTrack.Api/Data/TeamMembershipLocks.cs) | C# | 11 | 0 | 3 | 14 |
| [BugTrack.Api/Entities/Enums/NotificationType.cs](/BugTrack.Api/Entities/Enums/NotificationType.cs) | C# | -2 | 0 | 0 | -2 |
| [BugTrack.Api/Entities/Ticket.cs](/BugTrack.Api/Entities/Ticket.cs) | C# | 1 | 0 | 0 | 1 |
| [BugTrack.Api/Migrations/20261203161442\_NewFixedDbMigration.Designer.cs](/BugTrack.Api/Migrations/20261203161442_NewFixedDbMigration.Designer.cs) | C# | 571 | 2 | 211 | 784 |
| [BugTrack.Api/Migrations/20261203161442\_NewFixedDbMigration.cs](/BugTrack.Api/Migrations/20261203161442_NewFixedDbMigration.cs) | C# | 71 | 3 | 14 | 88 |
| [BugTrack.Api/Migrations/20261204061411\_UpdateProjectGitLinkAndReservations.Designer.cs](/BugTrack.Api/Migrations/20261204061411_UpdateProjectGitLinkAndReservations.Designer.cs) | C# | 572 | 2 | 211 | 785 |
| [BugTrack.Api/Migrations/20261204061411\_UpdateProjectGitLinkAndReservations.cs](/BugTrack.Api/Migrations/20261204061411_UpdateProjectGitLinkAndReservations.cs) | C# | 30 | 3 | 4 | 37 |
| [BugTrack.Api/Migrations/ApplicationDbContextModelSnapshot.cs](/BugTrack.Api/Migrations/ApplicationDbContextModelSnapshot.cs) | C# | 2 | 0 | 0 | 2 |
| [BugTrack.Api/Program.cs](/BugTrack.Api/Program.cs) | C# | 9 | 0 | 1 | 10 |
| [BugTrack.Api/Services/DeveloperDashboardService.cs](/BugTrack.Api/Services/DeveloperDashboardService.cs) | C# | -2 | 0 | 0 | -2 |
| [BugTrack.Api/Services/DeveloperTicketService.cs](/BugTrack.Api/Services/DeveloperTicketService.cs) | C# | 53 | 0 | 12 | 65 |
| [BugTrack.Api/Services/NotificationService.cs](/BugTrack.Api/Services/NotificationService.cs) | C# | 56 | 0 | 8 | 64 |
| [BugTrack.Api/Services/ProjectQueryService.cs](/BugTrack.Api/Services/ProjectQueryService.cs) | C# | 129 | 0 | 21 | 150 |
| [BugTrack.Api/Services/ProjectReservationService.cs](/BugTrack.Api/Services/ProjectReservationService.cs) | C# | 34 | 0 | 9 | 43 |
| [BugTrack.Api/Services/ProjectService.cs](/BugTrack.Api/Services/ProjectService.cs) | C# | 125 | 0 | 31 | 156 |
| [BugTrack.Api/Services/ProjectTicketService.cs](/BugTrack.Api/Services/ProjectTicketService.cs) | C# | 97 | 0 | 25 | 122 |
| [BugTrack.Api/Services/TeamMembershipService.cs](/BugTrack.Api/Services/TeamMembershipService.cs) | C# | 80 | 0 | 15 | 95 |
| [BugTrack.Api/Services/TeamQueryService.cs](/BugTrack.Api/Services/TeamQueryService.cs) | C# | 81 | 0 | 18 | 99 |
| [BugTrack.Api/Services/TicketDetailsQuery.cs](/BugTrack.Api/Services/TicketDetailsQuery.cs) | C# | 58 | 0 | 10 | 68 |
| [create-team/script.js](/create-team/script.js) | JavaScript | -31 | 0 | -4 | -35 |
| [create-team/style.css](/create-team/style.css) | PostCSS | -58 | 0 | -7 | -65 |
| [developer-ticket/index.html](/developer-ticket/index.html) | HTML | 80 | 0 | 8 | 88 |
| [developer-ticket/script.js](/developer-ticket/script.js) | JavaScript | 125 | 0 | 18 | 143 |
| [developer-ticket/style.css](/developer-ticket/style.css) | PostCSS | 282 | 0 | 51 | 333 |
| [main-page-develop/script.js](/main-page-develop/script.js) | JavaScript | -4 | 0 | 0 | -4 |
| [main-page-develop/style.css](/main-page-develop/style.css) | PostCSS | 5 | 0 | 1 | 6 |
| [main-style.css](/main-style.css) | PostCSS | 73 | 0 | 10 | 83 |
| [main\_script.js](/main_script.js) | JavaScript | 47 | 0 | 4 | 51 |
| [project-w-r/index.html](/project-w-r/index.html) | HTML | -1 | 0 | 0 | -1 |
| [project-w-r/script.js](/project-w-r/script.js) | JavaScript | 44 | 0 | 7 | 51 |
| [project-w-r/style.css](/project-w-r/style.css) | PostCSS | 6 | 0 | 2 | 8 |
| [project-w-r/tickets.html](/project-w-r/tickets.html) | HTML | 48 | 0 | 3 | 51 |
| [team-page/index.html](/team-page/index.html) | HTML | 11 | 0 | 2 | 13 |
| [team-page/script.js](/team-page/script.js) | JavaScript | 43 | 0 | 12 | 55 |
| [team-page/style.css](/team-page/style.css) | PostCSS | 7 | 0 | 1 | 8 |

[Summary](results.md) / [Details](details.md) / [Diff Summary](diff.md) / Diff Details