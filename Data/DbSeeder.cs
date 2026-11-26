using CourseConnect.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Data;

/// <summary>
/// Applies migrations and seeds roles, the initial administrator, categories, settings and (optionally) demo data.
/// Passwords are NEVER stored in source control: they come from user-secrets or environment variables.
///   SeedAdmin:Email / SeedAdmin:Password     -> initial administrator (skipped when no password is configured)
///   Seed:SamplePassword                      -> when set, demo instructors/student/courses are created
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");
        var config = sp.GetRequiredService<IConfiguration>();
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();

        if (config.GetValue("Database:ApplyMigrationsOnStartup", true))
        {
            if (db.Database.GetMigrations().Any())
            {
                await db.Database.MigrateAsync();
            }
            else
            {
                // Convenience fallback for a first run before "dotnet ef migrations add InitialCreate" has been executed.
                // Create the migration (see README) for a proper, evolvable schema.
                logger.LogWarning("No EF Core migrations found - creating the schema with EnsureCreated(). " +
                                  "Run 'dotnet ef migrations add InitialCreate' and 'dotnet ef database update' instead.");
                await db.Database.EnsureCreatedAsync();
            }
        }

        // ---- roles
        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // ---- initial administrator (controlled provisioning only)
        var adminEmail = config["SeedAdmin:Email"];
        var adminPassword = config["SeedAdmin:Password"];
        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var admin = await userManager.FindByEmailAsync(adminEmail);
            if (admin == null)
            {
                admin = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FullName = config["SeedAdmin:FullName"] ?? "Administrator",
                    EmailConfirmed = true,
                    IsActive = true
                };
                var result = await userManager.CreateAsync(admin, adminPassword);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(admin, AppRoles.Admin);
                    logger.LogInformation("Initial administrator {Email} created.", adminEmail);
                }
                else
                {
                    logger.LogError("Could not create administrator: {Errors}", string.Join("; ", result.Errors.Select(e => e.Description)));
                }
            }
            else if (!await userManager.IsInRoleAsync(admin, AppRoles.Admin))
            {
                await userManager.AddToRoleAsync(admin, AppRoles.Admin);
            }
        }
        else if (!(await userManager.GetUsersInRoleAsync(AppRoles.Admin)).Any())
        {
            logger.LogWarning("No administrator exists and SeedAdmin:Password is not configured. " +
                              "Run: dotnet user-secrets set \"SeedAdmin:Password\" \"<strong password>\" and restart.");
        }

        // ---- platform settings
        if (!await db.PlatformSettings.AnyAsync(s => s.Key == SettingKeys.RequireCourseApproval))
            db.PlatformSettings.Add(new PlatformSetting { Key = SettingKeys.RequireCourseApproval, Value = "false" });
        if (!await db.PlatformSettings.AnyAsync(s => s.Key == SettingKeys.AllowPublicRegistration))
            db.PlatformSettings.Add(new PlatformSetting { Key = SettingKeys.AllowPublicRegistration, Value = "true" });

        // ---- categories
        if (!await db.Categories.AnyAsync())
        {
            db.Categories.AddRange(
                new Category { Name = "Programming", Description = "Learn to code in C#, Java, Python and more." },
                new Category { Name = "Web Development", Description = "HTML, CSS, JavaScript and modern frameworks." },
                new Category { Name = "Data Science", Description = "Statistics, analytics, machine learning and AI." },
                new Category { Name = "Databases", Description = "SQL, database design and administration." },
                new Category { Name = "Computer Science Fundamentals", Description = "Algorithms, data structures, operating systems and networks." },
                new Category { Name = "Soft Skills", Description = "Communication, productivity and career skills." });
        }
        await db.SaveChangesAsync();

        // ---- optional demo data
        var samplePassword = config["Seed:SamplePassword"];
        if (!string.IsNullOrWhiteSpace(samplePassword) && !await db.Courses.AnyAsync())
        {
            await SeedSampleDataAsync(db, userManager, samplePassword, logger);
        }

        // ---- extra catalogue (56 courses). Safe to run on every start: existing titles are skipped.
        if (!string.IsNullOrWhiteSpace(samplePassword))
        {
            await SeedCatalogueAsync(db, userManager, samplePassword, logger);
        }
    }

    private static async Task<ApplicationUser> EnsureUserAsync(UserManager<ApplicationUser> um, string email, string name, string role, string password, ILogger logger)
    {
        var user = await um.FindByEmailAsync(email);
        if (user != null) return user;
        user = new ApplicationUser { UserName = email, Email = email, FullName = name, EmailConfirmed = true, IsActive = true };
        var result = await um.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            logger.LogError("Could not create sample user {Email}: {Errors}", email, string.Join("; ", result.Errors.Select(e => e.Description)));
            return null;
        }
        await um.AddToRoleAsync(user, role);
        return user;
    }

    private static async Task SeedSampleDataAsync(ApplicationDbContext db, UserManager<ApplicationUser> um, string password, ILogger logger)
    {
        var instructor = await EnsureUserAsync(um, "instructor@courseconnect.local", "Dr. Asha Verma", AppRoles.Instructor, password, logger);
        var student = await EnsureUserAsync(um, "student@courseconnect.local", "Rahul Mehta", AppRoles.Student, password, logger);
        if (instructor == null || student == null) return;

        var category = await db.Categories.FirstAsync(c => c.Name == "Programming");

        var course = new Course
        {
            Title = "C# Programming Fundamentals",
            Description = "A hands-on introduction to C# and the .NET platform. You will learn variables, control flow, methods, classes and how to build small console applications.",
            CategoryId = category.CategoryId,
            InstructorId = instructor.Id,
            DifficultyLevel = DifficultyLevel.Beginner,
            LearningObjectives = "Understand C# syntax and the .NET runtime\nWrite methods and use control flow\nModel problems with classes and objects\nDebug simple programs",
            IsPublished = true,
            Status = CourseStatus.Approved
        };

        var module1 = new Module { Title = "Getting Started", Description = "Tools, setup and your first program.", DisplayOrder = 1 };
        module1.Lessons.Add(new Lesson
        {
            Title = "What is C# and .NET?",
            ContentType = LessonContentType.Text,
            DisplayOrder = 1,
            Content = "C# is a modern, object-oriented programming language created by Microsoft.\n\n" +
                      ".NET is the platform that runs C# programs. It provides the runtime (CLR), the base class library, and tooling such as the dotnet CLI.\n\n" +
                      "In this lesson you will install the .NET SDK and run your first program with `dotnet new console`."
        });
        module1.Lessons.Add(new Lesson
        {
            Title = "Your first program (video)",
            ContentType = LessonContentType.Video,
            DisplayOrder = 2,
            Content = "Watch the walkthrough, then try the exercise yourself.",
            ResourcePathOrUrl = "https://www.youtube.com/watch?v=GhQdlIFylQ8"
        });

        var module2 = new Module { Title = "Language Basics", Description = "Variables, types and control flow.", DisplayOrder = 2 };
        module2.Lessons.Add(new Lesson
        {
            Title = "Variables and data types",
            ContentType = LessonContentType.Text,
            DisplayOrder = 1,
            Content = "A variable stores a value. C# is statically typed, so every variable has a type such as int, double, string or bool.\n\nExample: int age = 20; string name = \"Asha\";"
        });
        module2.Lessons.Add(new Lesson
        {
            Title = "Conditions and loops",
            ContentType = LessonContentType.Text,
            DisplayOrder = 2,
            Content = "Use if/else to choose between paths, and for/while/foreach to repeat work.\n\nTry writing a loop that prints the numbers from 1 to 10."
        });

        course.Modules.Add(module1);
        course.Modules.Add(module2);

        var quiz = new Quiz { Title = "C# Basics Quiz", Description = "Check your understanding of the first modules.", MaximumAttempts = 3 };
        quiz.Questions.Add(new QuizQuestion { QuestionText = "Which keyword declares a whole-number variable in C#?", OptionA = "string", OptionB = "int", OptionC = "bool", OptionD = "double", CorrectOption = "B", Marks = 2 });
        quiz.Questions.Add(new QuizQuestion { QuestionText = "What does the .NET CLR do?", OptionA = "Designs web pages", OptionB = "Stores database tables", OptionC = "Runs and manages C# programs", OptionD = "Compiles CSS", CorrectOption = "C", Marks = 2 });
        quiz.Questions.Add(new QuizQuestion { QuestionText = "Which loop is best when you know how many times to repeat?", OptionA = "for", OptionB = "if", OptionC = "switch", OptionD = "using", CorrectOption = "A", Marks = 1 });
        quiz.TotalMarks = quiz.Questions.Sum(q => q.Marks);
        quiz.PassingMarks = 3;
        course.Quizzes.Add(quiz);

        course.Assignments.Add(new Assignment
        {
            Title = "Build a number guessing game",
            Description = "Write a console program that picks a random number from 1 to 100 and lets the user guess until correct. Submit your code (paste it, or upload a .zip) and a short explanation.",
            DueDate = DateTime.UtcNow.AddDays(14),
            MaximumMarks = 50
        });

        db.Courses.Add(course);
        await db.SaveChangesAsync();
        logger.LogInformation("Sample data created (instructor@courseconnect.local / student@courseconnect.local).");
    }

    // ------------------------------------------------------------------------------------------
    // Extra course catalogue
    // ------------------------------------------------------------------------------------------

    private static readonly (string Name, string Email)[] ExtraInstructors =
    {
        ("Prof. Neha Kulkarni", "neha.kulkarni@courseconnect.local"),
        ("Arjun Nair", "arjun.nair@courseconnect.local"),
        ("Dr. Meera Iyer", "meera.iyer@courseconnect.local"),
        ("Vikram Singh", "vikram.singh@courseconnect.local"),
        ("Priya Desai", "priya.desai@courseconnect.local"),
    };

    // Category name, Title, Level, Description
    private static readonly (string Category, string Title, DifficultyLevel Level, string Description)[] Catalogue =
    {
        // ---- Programming
        ("Programming", "Python Programming for Beginners", DifficultyLevel.Beginner, "Learn Python from the ground up: syntax, data types, functions, files and small automation projects."),
        ("Programming", "Advanced C# and .NET Features", DifficultyLevel.Advanced, "Go deeper into generics, delegates, LINQ, pattern matching, records and memory management in modern .NET."),
        ("Programming", "Java Programming Essentials", DifficultyLevel.Beginner, "Master core Java including classes, collections, exceptions and the standard library."),
        ("Programming", "Object-Oriented Programming Principles", DifficultyLevel.Intermediate, "Understand encapsulation, inheritance, polymorphism and abstraction, and apply SOLID design in real code."),
        ("Programming", "Design Patterns in C#", DifficultyLevel.Advanced, "Apply the classic creational, structural and behavioural patterns to build flexible, maintainable systems."),
        ("Programming", "Clean Code and Refactoring", DifficultyLevel.Intermediate, "Write readable code, spot code smells and refactor safely with confidence."),
        ("Programming", "Unit Testing with xUnit and NUnit", DifficultyLevel.Intermediate, "Write reliable automated tests, use mocking and adopt test-driven development."),
        ("Programming", "Building REST APIs with ASP.NET Core", DifficultyLevel.Intermediate, "Design, build, document and secure RESTful web APIs using ASP.NET Core and JWT."),
        ("Programming", "Kotlin for Android Development", DifficultyLevel.Intermediate, "Build your first Android apps using Kotlin, Jetpack components and Material Design."),
        ("Programming", "Git and GitHub for Developers", DifficultyLevel.Beginner, "Track changes, branch, merge and collaborate through pull requests like a professional team."),
        ("Programming", "Asynchronous Programming in C#", DifficultyLevel.Advanced, "Use async/await, tasks, cancellation and parallelism to build responsive, scalable applications."),
        ("Programming", "Go Programming Language Basics", DifficultyLevel.Beginner, "Get started with Go: types, goroutines, channels and building small command-line tools."),

        // ---- Web Development
        ("Web Development", "HTML5 and CSS3 Foundations", DifficultyLevel.Beginner, "Build and style well-structured web pages using semantic HTML5 and modern CSS."),
        ("Web Development", "Responsive Design with Bootstrap 5", DifficultyLevel.Beginner, "Create mobile-first layouts quickly using the Bootstrap 5 grid, components and utilities."),
        ("Web Development", "JavaScript Essentials", DifficultyLevel.Beginner, "Learn JavaScript fundamentals and manipulate the DOM to make pages interactive."),
        ("Web Development", "Modern JavaScript (ES6+)", DifficultyLevel.Intermediate, "Use modules, arrow functions, destructuring, promises and fetch to write modern JavaScript."),
        ("Web Development", "TypeScript Fundamentals", DifficultyLevel.Intermediate, "Add static typing to JavaScript with interfaces, generics and strict compiler settings."),
        ("Web Development", "React for Beginners", DifficultyLevel.Intermediate, "Build component-based user interfaces with React, hooks and state management."),
        ("Web Development", "Node.js and Express Backend Development", DifficultyLevel.Intermediate, "Create server-side applications and APIs with Node.js, Express and middleware."),
        ("Web Development", "ASP.NET Core MVC Web Development", DifficultyLevel.Intermediate, "Build data-driven web applications with MVC, Razor views, Identity and Entity Framework Core."),
        ("Web Development", "Web Accessibility and UX Basics", DifficultyLevel.Beginner, "Design inclusive, usable websites following WCAG guidelines and core UX principles."),
        ("Web Development", "Web Security and OWASP Top 10", DifficultyLevel.Advanced, "Understand and defend against injection, XSS, CSRF and other common web vulnerabilities."),

        // ---- Data Science
        ("Data Science", "Introduction to Data Science", DifficultyLevel.Beginner, "Explore the data science workflow from collecting and cleaning data to communicating insights."),
        ("Data Science", "Statistics for Data Analysis", DifficultyLevel.Beginner, "Learn descriptive statistics, probability, distributions and hypothesis testing with practical examples."),
        ("Data Science", "Data Analysis with Python and Pandas", DifficultyLevel.Intermediate, "Clean, transform and analyse real datasets using Pandas and NumPy."),
        ("Data Science", "Data Visualization with Power BI", DifficultyLevel.Beginner, "Turn raw data into interactive dashboards and reports with Power BI."),
        ("Data Science", "Machine Learning Foundations", DifficultyLevel.Intermediate, "Understand regression, classification and clustering and train your first models with scikit-learn."),
        ("Data Science", "Deep Learning with Neural Networks", DifficultyLevel.Advanced, "Build and train neural networks for images and sequences using modern deep learning tools."),
        ("Data Science", "Natural Language Processing Basics", DifficultyLevel.Advanced, "Process and analyse text with tokenisation, embeddings and transformer-based models."),
        ("Data Science", "Introduction to Generative AI", DifficultyLevel.Beginner, "Learn how large language models work, prompting techniques and responsible AI use."),
        ("Data Science", "Excel for Data Analysis", DifficultyLevel.Beginner, "Use formulas, pivot tables and charts in Excel to analyse and present data."),

        // ---- Databases
        ("Databases", "SQL Fundamentals", DifficultyLevel.Beginner, "Query and modify relational data with SELECT, JOIN, GROUP BY and basic DDL."),
        ("Databases", "Advanced SQL and Query Optimization", DifficultyLevel.Advanced, "Use window functions, CTEs, indexes and execution plans to write fast, powerful queries."),
        ("Databases", "Database Design and Normalization", DifficultyLevel.Intermediate, "Model data with ER diagrams, keys and normal forms to design clean relational schemas."),
        ("Databases", "SQL Server Administration Basics", DifficultyLevel.Intermediate, "Learn backups, security, indexing and monitoring for SQL Server databases."),
        ("Databases", "NoSQL with MongoDB", DifficultyLevel.Intermediate, "Work with document databases: schema design, queries, indexing and aggregation pipelines."),
        ("Databases", "Entity Framework Core in Practice", DifficultyLevel.Intermediate, "Map classes to tables, manage migrations, relationships and optimise EF Core queries."),
        ("Databases", "Data Warehousing Concepts", DifficultyLevel.Advanced, "Understand star schemas, ETL processes and analytics architectures for business intelligence."),
        ("Databases", "SQLite and Lightweight Databases", DifficultyLevel.Beginner, "Use SQLite for desktop, mobile and prototype applications without any server setup."),

        // ---- Computer Science Fundamentals
        ("Computer Science Fundamentals", "Data Structures Fundamentals", DifficultyLevel.Intermediate, "Study arrays, linked lists, stacks, queues, trees, hash tables and graphs with code examples."),
        ("Computer Science Fundamentals", "Algorithms and Complexity", DifficultyLevel.Intermediate, "Analyse algorithms with Big-O and master searching, sorting and recursion techniques."),
        ("Computer Science Fundamentals", "Operating Systems Concepts", DifficultyLevel.Intermediate, "Explore processes, threads, scheduling, memory management and file systems."),
        ("Computer Science Fundamentals", "Computer Networks Essentials", DifficultyLevel.Beginner, "Understand the OSI and TCP/IP models, IP addressing, DNS, HTTP and network security basics."),
        ("Computer Science Fundamentals", "Computer Architecture Basics", DifficultyLevel.Beginner, "See how CPUs, memory, caches and instruction sets work together inside a computer."),
        ("Computer Science Fundamentals", "Introduction to Cloud Computing", DifficultyLevel.Beginner, "Learn IaaS, PaaS and SaaS and get started with core Azure and AWS services."),
        ("Computer Science Fundamentals", "Docker and Containers Essentials", DifficultyLevel.Intermediate, "Package, ship and run applications with Docker images, volumes and Docker Compose."),
        ("Computer Science Fundamentals", "Cybersecurity Fundamentals", DifficultyLevel.Beginner, "Learn the core concepts of threats, cryptography, authentication and safe security practices."),
        ("Computer Science Fundamentals", "Software Engineering and Agile Methods", DifficultyLevel.Beginner, "Cover the software lifecycle, requirements, UML, Scrum and Kanban in team projects."),

        // ---- Soft Skills
        ("Soft Skills", "Effective Communication Skills", DifficultyLevel.Beginner, "Improve your written, verbal and listening skills for study and the workplace."),
        ("Soft Skills", "Public Speaking with Confidence", DifficultyLevel.Beginner, "Overcome nerves and deliver clear, engaging presentations to any audience."),
        ("Soft Skills", "Time Management and Productivity", DifficultyLevel.Beginner, "Plan your day, prioritise tasks and build habits that keep you focused and productive."),
        ("Soft Skills", "Critical Thinking and Problem Solving", DifficultyLevel.Intermediate, "Analyse information, challenge assumptions and make better, evidence-based decisions."),
        ("Soft Skills", "Teamwork and Collaboration", DifficultyLevel.Beginner, "Work effectively in teams, resolve conflict and communicate across remote and in-person settings."),
        ("Soft Skills", "Resume Writing and Interview Skills", DifficultyLevel.Beginner, "Craft a strong resume and LinkedIn profile and prepare confidently for technical and HR interviews."),
        ("Soft Skills", "Project Management Essentials", DifficultyLevel.Intermediate, "Plan scope, schedule, budget and risk, and track delivery of projects from start to finish."),
        ("Soft Skills", "Technical Writing for Professionals", DifficultyLevel.Intermediate, "Write clear documentation, reports and emails that technical and non-technical readers understand."),
    };

    private static async Task SeedCatalogueAsync(ApplicationDbContext db, UserManager<ApplicationUser> um, string password, ILogger logger)
    {
        // Instructors who will own the courses
        var instructors = new List<ApplicationUser>();
        foreach (var (name, email) in ExtraInstructors)
        {
            var u = await EnsureUserAsync(um, email, name, AppRoles.Instructor, password, logger);
            if (u != null) instructors.Add(u);
        }
        var main = await um.FindByEmailAsync("instructor@courseconnect.local");
        if (main != null) instructors.Add(main);
        if (instructors.Count == 0) return;

        var categories = await db.Categories.ToDictionaryAsync(c => c.Name, c => c.CategoryId);
        var existingTitles = (await db.Courses.Select(c => c.Title).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var added = 0;
        for (var i = 0; i < Catalogue.Length; i++)
        {
            var item = Catalogue[i];
            if (existingTitles.Contains(item.Title)) continue;
            if (!categories.TryGetValue(item.Category, out var categoryId)) continue;

            var course = new Course
            {
                Title = item.Title,
                Description = item.Description,
                CategoryId = categoryId,
                InstructorId = instructors[i % instructors.Count].Id,
                DifficultyLevel = item.Level,
                LearningObjectives = $"Understand the core concepts of {item.Title}\nApply the ideas in hands-on exercises\nAvoid common mistakes and follow good practice\nBuild confidence to continue with more advanced topics",
                IsPublished = true,
                Status = CourseStatus.Approved
            };

            var m1 = new Module { Title = "Introduction", Description = "Overview and key concepts.", DisplayOrder = 1 };
            m1.Lessons.Add(new Lesson
            {
                Title = "Course overview",
                ContentType = LessonContentType.Text,
                DisplayOrder = 1,
                Content = $"Welcome to {item.Title}.\n\n{item.Description}\n\nIn this course you will move step by step from the basics to practical, real-world examples."
            });
            m1.Lessons.Add(new Lesson
            {
                Title = "Key concepts",
                ContentType = LessonContentType.Text,
                DisplayOrder = 2,
                Content = $"This lesson introduces the vocabulary and core ideas behind {item.Title}. Take notes as you read and list any questions to explore in the next module."
            });

            var m2 = new Module { Title = "Hands-on Practice", Description = "Apply what you have learned.", DisplayOrder = 2 };
            m2.Lessons.Add(new Lesson
            {
                Title = "Guided walkthrough",
                ContentType = LessonContentType.Text,
                DisplayOrder = 1,
                Content = $"Follow a worked example that applies the main ideas of {item.Title}. Try to predict each step before reading the explanation."
            });
            m2.Lessons.Add(new Lesson
            {
                Title = "Practice exercise",
                ContentType = LessonContentType.Text,
                DisplayOrder = 2,
                Content = "Complete the exercise on your own, then compare your solution with a classmate or your instructor."
            });

            course.Modules.Add(m1);
            course.Modules.Add(m2);
            db.Courses.Add(course);
            added++;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded {Count} additional courses.", added);
        }
    }
}