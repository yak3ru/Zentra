# Zentra – Employee Leave and Overtime Management System

Zentra is an academic web application for manufacturing personnel. It centralizes employee leave, overtime and undertime requests using three role-based portals.

## Features

- Employee: submit, edit or cancel pending requests; view request history and leave balances.
- Manager: review requests for assigned departments and view departmental records.
- Admin: manage employees, accounts, departments, leave types and annual leave balances; view reports and audit records.
- Role-based access, password hashing, login protection and request validation.
- Optional AI summaries of aggregate workforce statistics (disabled by default).

## Technology stack

- C#, ASP.NET Core MVC (.NET 10)
- Entity Framework Core and MySQL
- Razor, HTML, CSS, Bootstrap and JavaScript
- xUnit for business-rule tests

## Project structure

```text
Zentra/
├── Database/
│   └── schema.sql
├── Zentra.Web/
├── Zentra.Tests/
├── Zentra.slnx
├── .gitignore
└── README.md
```

## Prerequisites

- .NET 10 SDK
- MySQL Server (8.4 or a compatible version supporting the schema)
- MySQL Workbench (optional graphical database client)
- Git

## 1. Clone the repository

```sh
git clone https://github.com/yak3ru/Zentra.git
cd Zentra
```

## 2. Set up the database

Start MySQL Server and connect as a database administrator.

For the supplied classroom demonstration, obtain the private database backup from the project team and import it into an empty local database using MySQL Workbench (Server > Data Import > Import from Self-Contained File). The backup already contains the existing accounts; do not run the public schema first.

Alternatively, for a fresh empty database, open `Database/schema.sql` in Workbench and execute it once. It creates the 12 tables and the required internal lock row, but **does not create login accounts**. The current application does not include a demo seeder or administrator bootstrap command. An authorized administrator provisioning step is needed before an empty database can be used to sign in.

Create a dedicated local MySQL application account if it does not already exist:

```sql
CREATE USER IF NOT EXISTS 'zentra_app'@'localhost'
IDENTIFIED BY 'REPLACE_WITH_LOCAL_DB_PASSWORD';

GRANT SELECT, INSERT, UPDATE, DELETE
ON zentra.* TO 'zentra_app'@'localhost';
```

Replace the placeholder with your chosen local database password. If the account already exists, use its configured password or ask the database administrator to update it. Do not use an application login password here.

## 3. Configure and run

From the repository root:

```sh
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=zentra;User ID=zentra_app;Password=REPLACE_WITH_LOCAL_DB_PASSWORD;" --project Zentra.Web
dotnet restore Zentra.slnx
dotnet build Zentra.slnx
dotnet dev-certs https --trust
dotnet run --project Zentra.Web
```

Open https://localhost:7147. Use HTTPS because the application uses secure cookies. The certificate trust step depends on your operating system.

## 4. Sign in

Use the assigned personnel ID, role and password supplied privately by the project team. The public schema contains no login accounts or credentials.

## 5. Tests

```sh
dotnet test Zentra.slnx
```

The repository includes xUnit business-rule tests. This README does not assert that tests have passed in every environment.

## Notes

- Leave balances are tracked by calendar year; pending requests do not deduct balances.
- Managers review requests; administrators manage master data and inspect request history.
- The system does not include payroll or biometric attendance.
- Optional AI insights require private configuration of `AI:Enabled`, `AI:ApiKey` and `AI:Model`; they are not required for the core application.
- Keep connection strings, private SQL backups, personnel information and login credentials out of the public repository. Provide authorized demonstration access separately.
