# BadmintonShop

A retail management system for a badminton equipment store: an **ASP.NET Core MVC** website for customers and a **Windows Forms** application for staff, both built on one shared **.NET 8** core library and a **SQL Server** database.

> Team project of 4 members for a university Software Engineering course.
> The user interface is in Vietnamese.

## Screenshots

### Customer website

![Home page](docs/images/web-home.png)

| Product catalog | Product detail |
|---|---|
| ![Product catalog](docs/images/web-products.png) | ![Product detail](docs/images/web-product-detail.png) |

### Staff desktop application

![Order management](docs/images/desktop-orders.png)

| Point of sale | Reports |
|---|---|
| ![Point of sale](docs/images/desktop-pos.png) | ![Revenue and expense report](docs/images/desktop-reports.png) |

## Features

### Web application (customers)

- Product catalog with search and filtering by category, brand and price
- Product detail pages with ratings and reviews
- Shopping cart and checkout with cash on delivery or **simulated** online payment
- Product, order-total and voucher discounts
- Registration, sign-in, profile management and password change
- Order history and order cancellation
- Guest order lookup with a **simulated** SMS one-time password
- Optional order confirmation email (requires SMTP configuration)

### Desktop application (staff)

- Dashboard, product and category management
- Product import from Excel with preview and validation
- Point of sale with voucher support
- Order processing with advanced filtering and PDF invoices
- Promotion, customer and review management
- Suppliers and goods receipts
- Revenue, expense and sales reports with Excel and PDF export
- Employee and account management
- Database backup and restore

### Roles (desktop)

| Role | Access |
|---|---|
| Administrator | All features |
| Manager | All features except employee accounts and backup/restore |
| Sales staff | Orders, point of sale and customers |
| Warehouse keeper | Suppliers and goods receipts |

## Tech Stack

| Area | Technology |
|---|---|
| Language and runtime | C#, .NET 8 |
| Web | ASP.NET Core MVC, Razor, Tailwind CSS |
| Desktop | Windows Forms |
| Data access | ADO.NET (`Microsoft.Data.SqlClient`), repository classes, no ORM |
| Database | SQL Server (triggers, stored procedure, constraints) |
| Security | BCrypt.Net-Next, ASP.NET Core cookie authentication |
| Documents | ClosedXML (Excel), PDFsharp / MigraDoc (PDF) |

## Architecture

```mermaid
flowchart LR
    Customer([Customer]) --> Web["BadmintonShop.Web<br/>ASP.NET Core MVC"]
    Staff([Staff]) --> Desktop["BadmintonShop.Desktop<br/>Windows Forms"]
    Web --> Core["BadmintonShop.Core<br/>Models · Repositories · Services"]
    Desktop --> Core
    Core --> DB[("SQL Server")]
```

- **Shared core library:** both applications use the same data access code and business services.
- **Layering:** repository classes in `Core` handle database access for controllers and forms.
- **Transactions:** operations that write to several tables, such as orders and goods receipts, are committed or rolled back as a whole.
- **Inventory integrity:** database triggers update stock and receipt totals, reject overselling and restock cancelled orders.
- **Caching:** frequently reused data, such as the product catalog and reports, is kept in memory for a limited time.

## Security

Implemented measures:

- Passwords are hashed with BCrypt (work factor 11).
- User input is passed to SQL queries as parameters.
- Web `POST` actions validate anti-forgery tokens (CSRF protection).
- Authentication cookies are `HttpOnly`; locked customer accounts are signed out on their next request.
- Return URLs are checked with `Url.IsLocalUrl` to prevent open redirects.
- Desktop features are restricted by role, both in the menu and when a screen is opened.
- Product image paths are validated against path traversal.
- HTTPS redirection is enabled, with HSTS outside the development environment.

Known limitations (this is a course project and is not production-ready):

- Online payment and SMS delivery are simulated.
- One-time passwords are displayed on screen for demonstration. In guest order lookup this is not restricted to the development environment, so it must be replaced with real delivery before any deployment.
- There is no application-wide rate limiting.

## Getting Started

### Prerequisites

- Windows 10 or 11 (required by the desktop application)
- .NET 8 SDK or later, with the .NET 8 runtimes
- SQL Server (Express is enough) and `sqlcmd` or SQL Server Management Studio

Node.js is not required: the compiled stylesheet is included.

### 1. Clone the repository

```bash
git clone https://github.com/kutin2005gl/BadmintonShop.git
cd BadmintonShop
```

### 2. Create the database

> **Warning:** the script **drops and recreates** any existing database named `BadmintonShop`.

```powershell
sqlcmd -S .\SQLEXPRESS -E -C -I -b -f 65001 -i database\BadmintonShop.sql
```

You can also open `database/BadmintonShop.sql` in SQL Server Management Studio and execute it. The script creates the schema, triggers and sample data.

### 3. Configure the connection string

The default connection string targets `.\SQLEXPRESS` with Windows authentication. To use another server without editing tracked files, set an environment variable:

```powershell
$env:ConnectionStrings__BadmintonShop = "Server=localhost;Database=BadmintonShop;Trusted_Connection=True;TrustServerCertificate=True;"
```

This applies to the current terminal session and is read by both applications.

### 4. Run

Web application, then open <http://localhost:5255>:

```powershell
dotnet run --project BadmintonShop.Web --launch-profile http
```

Desktop application:

```powershell
dotnet run --project BadmintonShop.Desktop
```

Alternatively, open `BadmintonShop.sln` in Visual Studio 2022.

### Demo accounts

Sample data for **local use only**. Change or remove these accounts before any deployment.

| Application | Role | Username | Password |
|---|---|---|---|
| Desktop | Administrator | `admin` | `Admin@123` |
| Desktop | Manager | `quanly` | `Quanly@123` |
| Desktop | Sales staff | `nhanvien` | `Nhanvien@123` |
| Desktop | Warehouse keeper | `kho` | `Quanly@123` |
| Web | Customer | `kh01@gmail.com` | `Khach@123` |

## Project Structure

```text
BadmintonShop/
├── BadmintonShop.Core/       # Models, repositories, business services
├── BadmintonShop.Web/        # ASP.NET Core MVC website
├── BadmintonShop.Desktop/    # Windows Forms application
├── database/                 # Schema, triggers, sample data, migrations
├── media/                    # Product images
├── tests/                    # Console-based test runner
├── tools/                    # Utility tools
├── docs/                     # Documentation and diagrams (Vietnamese)
└── BadmintonShop.sln
```

## Testing

Tests are a console application, so run them with `dotnet run`:

```powershell
dotnet run --project tests/BadmintonShop.SV4.Checks
```

The default run covers checks that need no database, such as report calculations, caching, filtering and file export.

Integration tests create new, separately named databases on the given server and do not delete them afterwards:

```powershell
dotnet run --project tests/BadmintonShop.SV4.Checks -- --integration --server ".\SQLEXPRESS"
```

## Documentation

The following documents are written in Vietnamese.

- [Architecture](docs/bao-cao/chuong-kien-truc.md)
- [Entity relationship diagram](docs/ERD.md)
- [Database description](docs/bao-cao/mo-ta-csdl.md)
- [System diagrams](docs/diagrams/README.md)
- [Installation guide](docs/bao-cao/huong-dan-cai-dat.md)
- [Team conventions](docs/CONTRIBUTING.md)
