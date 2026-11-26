# CourseConnect – Online Learning Platform

ASP.NET Core MVC (.NET 10) · C# · Entity Framework Core · ASP.NET Core Identity · SQL Server · Bootstrap 5 · Chart.js

A role-based LMS with **Admin**, **Instructor** and **Student** dashboards: course catalog, enrollment, modules/lessons,
auto-graded quizzes, assignments with file upload and grading, progress tracking, notifications, moderation and analytics.

> **Honest note:** this project was authored without access to a .NET SDK, so it has not been compiled or run by its author.
> It was reviewed carefully by hand, but expect to possibly fix a small typo or two on first build. Section 9 lists what to check first.

## 1. Prerequisites
- Visual Studio 2022 (17.14+) or newer with the *ASP.NET and web development* workload, **or** the .NET SDK + any editor
- .NET 10 SDK (`dotnet --version` → 10.x). For .NET 8/9 change `<TargetFramework>` and the package versions in `CourseConnect.csproj` to the same major version.
- SQL Server LocalDB (installed with Visual Studio), SQL Server Express, or any SQL Server instance
- Internet access when running (Bootstrap, Bootstrap Icons, jQuery and Chart.js are loaded from CDNs)

## 2. Open and restore
**Visual Studio:** File ▸ Open ▸ Project/Solution ▸ `CourseConnect.csproj` (it restores NuGet packages automatically).
**CLI:** `cd CourseConnect && dotnet restore`

Creating the project from scratch instead: *New Project ▸ ASP.NET Core Web App (Model-View-Controller) ▸ .NET 10 ▸ Authentication: None*, then copy these folders/files over it.

Packages (already listed in the `.csproj`):
```
Microsoft.AspNetCore.Identity.EntityFrameworkCore
Microsoft.EntityFrameworkCore.SqlServer
Microsoft.EntityFrameworkCore.Design
Microsoft.EntityFrameworkCore.Tools
```
Package Manager Console equivalent: `Install-Package Microsoft.EntityFrameworkCore.SqlServer -Version 10.0.0` (repeat per package).

## 3. Configure the database
`appsettings.json` ships with a LocalDB development connection string (no credentials):
```
Server=(localdb)\MSSQLLocalDB;Database=CourseConnectDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True
```
For another server, override it without editing source control:
```
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=YOUR_SERVER;Database=CourseConnectDb;User Id=YOUR_USER;Password=YOUR_PASSWORD;TrustServerCertificate=True"
```
or set the environment variable `ConnectionStrings__DefaultConnection`.

## 4. Create the initial administrator (secure provisioning)
Admins can **never** be created through registration. The first admin is created at startup from configuration; the password is never stored in a file:
```
cd CourseConnect
dotnet user-secrets set "SeedAdmin:Password" "Choose-A-Strong-P@ssw0rd1"
dotnet user-secrets set "SeedAdmin:Email" "admin@courseconnect.local"     # optional, this is the default
```
(Production: use environment variables `SeedAdmin__Email` / `SeedAdmin__Password`, then remove the password afterwards.)
Optional demo data (a demo instructor, student, and a sample course with quiz and assignment):
```
dotnet user-secrets set "Seed:SamplePassword" "Demo-P@ssw0rd123"
```
This creates `instructor@courseconnect.local` and `student@courseconnect.local` with that password.

## 5. Create and apply migrations
**Package Manager Console:**
```
Add-Migration InitialCreate
Update-Database
```
**.NET CLI:**
```
dotnet tool install --global dotnet-ef        # once
dotnet ef migrations add InitialCreate
dotnet ef database update
```
(If you skip this, the app falls back to `EnsureCreated()` on the first run and logs a warning. Use real migrations for anything beyond a quick try-out, and do not mix the two on the same database.)
On startup the app also applies pending migrations (`Database:ApplyMigrationsOnStartup`), seeds roles, the admin, categories and platform settings.

## 6. Run
Visual Studio: **F5**. CLI: `dotnet run` → open the printed URL (`https://localhost:7180`).

## 7. Project structure
```
Controllers/   Home, Account, Courses, Student, Learn, Instructor(+Content, +Assessment), Admin, Files
Services/      FileStorage, Enrollment, Progress, Quiz, Notification, Settings, Course, Analytics, VideoEmbed
Models/        Entities (ApplicationUser, Course, Category, Enrollment, Module, Lesson, LessonProgress, Quiz,
               QuizQuestion, QuizAttempt, Assignment, AssignmentSubmission, Notification, PlatformSetting)
ViewModels/    Form and page models, PaginatedList
Data/          ApplicationDbContext, DbSeeder
ViewComponents/NotificationBell
Views/         Razor views per controller + Shared (_Layout, _Sidebar, _Pager, _CourseCard, _Alerts)
wwwroot/       css/site.css, js/site.js, uploads/images (public images only)
App_Data/      PRIVATE uploads (materials, submissions) - never served as static files
```

## 8. Security design (summary)
- Identity password hashing, lockout after 5 failures, cookie validation signs out deactivated/suspended users immediately.
- Role policies `AdminOnly` / `InstructorOnly` / `StudentOnly`; instructors can only touch courses where `InstructorId == current user` (checked in every query, returns 404 otherwise).
- Admin role cannot be selected at registration or assigned from the UI; admins cannot be modified from the Users page.
- Global anti-forgery validation on every POST (`AutoValidateAntiforgeryToken`).
- Quizzes: correct answers never leave the server; the score is computed server-side; enrollment, publish state and attempt limits are enforced.
- Uploads: extension allow-list, MIME check, magic-byte check, size limits, double-extension blocking, random stored names. Submissions and materials live in `App_Data` and are only downloadable through `FilesController` after an authorization check, as attachments with `nosniff`.
- Lesson text is HTML-encoded (never rendered as HTML); video URLs are restricted to http(s); only YouTube/Vimeo are embedded.
- Secrets (DB password, admin password) come from user-secrets / environment variables, never from source.
- DB constraints: unique `(StudentId, CourseId)` enrollment, `ProgressPercentage` 0–100 CHECK, marks CHECKs, correct option ∈ A–D, one submission per student per assignment.

Known simplifications: all timestamps/due dates are **UTC**; there is no e-mail sending (so no e-mail confirmation / password reset); quiz attempt limits are not protected by a serializable transaction under extreme concurrency.

## 9. If the first build shows errors
Most likely places: package versions (match your SDK's major version), and any `using`/overload differences. Run `dotnet build` and fix the listed lines; the code is intentionally plain C# without exotic features.
Database troubleshooting:
- *Cannot open server / network error* → check the connection string, that SQL Server/LocalDB is running (`sqllocaldb start MSSQLLocalDB`).
- *Login failed* → use `Trusted_Connection=True` for LocalDB, or correct user/password for SQL auth.
- *SSL / certificate error* → keep `TrustServerCertificate=True` for development.
- *"There is already an object named ..."* → you mixed `EnsureCreated` and migrations: drop the database (`dotnet ef database drop`) and run `dotnet ef database update`.
- *Pending model changes* → `dotnet ef migrations add <Name>` then `dotnet ef database update`.
- *No admin can log in* → set `SeedAdmin:Password` (see section 4) and restart; check the console for the warning.

## 10. Test plan (manual)
Use the sample data from section 4 or register users yourself.

| # | Scenario | Steps | Expected |
|---|----------|-------|----------|
| 1 | Student registration/login | Register ▸ choose *Student* | Redirected to **Student dashboard**; sidebar shows student menu |
| 2 | Instructor registration/login | Register ▸ *Instructor* | **Instructor dashboard** |
| 3 | Role redirection | Log in as each role; visit `/Account/Dashboard` | Each lands on own dashboard |
| 4 | Admin cannot self-register | Try POST `Role=Admin` to `/Account/Register` | Validation error; no account |
| 5 | Unauthorized access | As student open `/Admin/Dashboard`, `/Instructor/Courses`; anonymous open `/Student/Dashboard` | Access Denied / redirect to Login |
| 6 | Course creation + publish | Instructor ▸ Create course ▸ add module + lesson ▸ Publish | Course appears in public catalog (or "pending" if approval is on) |
| 7 | Publish validation | Publish a course with no lessons | Error message |
| 8 | Ownership | Instructor B opens `/Instructor/EditCourse/{id of A's course}` | 404 |
| 9 | Enrollment | Student ▸ Course details ▸ Enroll | Appears in My Courses |
| 10 | Duplicate enrollment | Enroll again / double-click | "Already enrolled", only one DB row |
| 11 | Lesson progress | Open lesson ▸ Mark completed | Progress % updates on course page, dashboard and instructor Enrollments |
| 12 | Quiz | Instructor adds questions (total marks auto-calculated); student takes quiz | Score, %, pass/fail shown; page source never contains the correct option |
| 13 | Attempt limit | Exceed *Maximum attempts* | "No attempts left" |
| 14 | Quiz without enrollment | Student not enrolled opens `/Learn/Quiz/{id}` | Error + redirect |
| 15 | Assignment submit | Student submits text and/or file | Appears in instructor *Submissions*; late flag after due date |
| 16 | Grading | Instructor ▸ Grade with marks ≤ max and feedback | Student sees grade/feedback in Grades; marks > max rejected |
| 17 | File validation | Upload `.exe`, `evil.exe.pdf`, a renamed `.txt` as `.pdf`, a >10 MB file | Each rejected with a message |
| 18 | Private files | Another student opens `/Files/Submission/{id}` | 403 / Access Denied |
| 19 | Admin user management | Admin ▸ Users ▸ deactivate / suspend / change role | Affected user is signed out and cannot log in; role changes apply |
| 20 | Moderation | Admin ▸ Settings ▸ require approval; instructor publishes; Admin ▸ Course approval ▸ Approve/Reject | Course goes live / returns with reason; instructor notified |
| 21 | Categories | Admin ▸ Categories ▸ add/edit/delete | Delete blocked when courses exist |
| 22 | Reports | Admin ▸ Dashboard / Reports | Cards and Chart.js charts reflect DB data |
| 23 | Persistence | Stop and restart the app | All data remains |

## 11. Default routes
`/` home · `/Courses` catalog · `/Account/Login|Register|Profile` · `/Student/*` · `/Learn/Course|Lesson|Quiz|Assignment/{id}` ·
`/Instructor/*`, `/InstructorContent/*`, `/InstructorAssessment/*` · `/Admin/*`
