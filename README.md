# Restaurant Carol App

![App Demo](RestaurantCarol.WPF/Images/clientVideo.mp4)

A restaurant ordering and management app built with **.NET 8**: an **ASP.NET Core REST API**, a **Blazor WebAssembly** client and the original **WPF** desktop application. All three use the same SQL Server database.

## Roles and scenarios (web)

| Role | What they can do |
|---|---|
| **Guest** | Browse the menu by category, search, filter out allergens, see dish details and nutrition values, fill a cart. |
| **Customer** | Everything a guest can, plus: place an order (checkout with server-side price calculation), manage delivery addresses, track orders and cancel them until they leave the kitchen, earn loyalty points. |
| **Chef** | See active orders and move them forward (*Registered → Preparing → Out for delivery*); add, edit and delete dishes; see low-stock dishes. |
| **Delivery driver** | See orders that are out for delivery (address, phone) and confirm delivery. |
| **Manager** | Everything a chef and a driver can do, plus: all orders (active or full history), cancel any unfinished order, daily statistics, low-stock report. |

Pricing rules (configurable in `appsettings.json`, section `Orders`):
- 5% discount if the food costs at least 200 lei **or** the customer has at least 3 delivered orders in the last 30 days;
- 15 lei delivery when the order (after discount) is under 100 lei, otherwise free;
- 1 loyalty point for every 10 lei of a non-cancelled order.

Prices are always read from the database on the server: the browser only sends dish ids and quantities.

Stock is **reserved when an order is placed** and released if the order is cancelled, so two orders cannot both get the last portions.

Features available only in the WPF app for now: photo upload, category management, combo menu management.

## Architecture

```
RestaurantCarol.Client   Blazor WebAssembly UI (pages, components, typed HTTP clients)
        │  HTTP + JSON, JWT in the Authorization header
RestaurantCarol.API      Controllers → Services (business rules) → repository interfaces
RestaurantCarol.Gateway  Repositories (ADO.NET, stored procedures only)
RestaurantCarol.Domain   Entities, enums, repository interfaces (no dependencies)
RestaurantCarol.Shared   DTOs shared by API and Client (same validation attributes on both sides)
RestaurantCarol.Infrastructure  JWT, BCrypt password hashing, global exception middleware
RestaurantCarol.WPF      Original desktop application
```

Security notes:
- passwords are hashed with BCrypt; new accounts are always created as *Customer* (the role is not taken from the request);
- every endpoint checks the role on the server (`[Authorize(Roles = ...)]`); customers can only see and change their own orders and addresses;
- the client removes an expired token and treats the user as signed out.

## Database

SQL Server 2017 or newer (the scripts use `STRING_AGG` and `CREATE OR ALTER`). The schema is in Third Normal Form: totals, loyalty points and the default address are not stored twice; they are computed from the data they depend on (views `PuncteFidelitate`, `ComandaDetalii`). All data access goes through stored procedures; placing an order, changing its status and deleting a dish run inside transactions.

### New database
Run the scripts from the `Database` folder in this order (SSMS or `sqlcmd`):

1. `01_CreareTabele.sql` – creates the database and the tables
2. `02_TipuriTabel.sql` – table types used as procedure parameters
3. `03_ProceduriStocate.sql` – views and stored procedures
4. `04_DateDeTest.sql` – test data (optional)

### Existing database (created with the old scripts)
Back it up, then run `05_MigrareBazaExistenta.sql`, followed by `02_TipuriTabel.sql` and `03_ProceduriStocate.sql`. The migration moves the old delivery addresses into the `AdresaLivrare` table, drops the redundant columns and reserves stock for orders that are still in progress.

### Test accounts

| Role | Email | Password |
|---|---|---|
| Customer | ion.popescu@test.ro | Client123! |
| Chef | maria.ionescu@carol.ro | Bucatar123! |
| Manager | manager@carol.ro | Manager123! |
| Delivery driver | george@livrator.com | livrator |

## How to Run

**Requirements:** Visual Studio 2022, .NET 8 SDK, SQL Server (SQLEXPRESS or any local instance)

1. Clone the repo.
2. Create the database (see above).
3. Update the connection string `RestaurantDB` in `RestaurantCarol.API/appsettings.json` (and `RestaurantCarol.WPF/App.config`) with your SQL Server instance name.
4. The JWT signing key for development is in `RestaurantCarol.API/appsettings.Development.json`. For any other environment set `Jwt__Key` (at least 32 characters) as an environment variable or user secret; the API refuses to start without it.
5. Set multiple startup projects in Visual Studio: `RestaurantCarol.API` and `RestaurantCarol.Client`, then press F5. The client expects the API at `http://localhost:5248/` (setting `ApiBaseUrl`).

## Tests and CI

`RestaurantCarol.Tests` (xUnit) covers the order pricing rules (`OrderPricingCalculator`), the shopping cart (`CartService`) and the mapping of exceptions to HTTP status codes (`ExceptionHandlingMiddleware`). Run them with:

```
dotnet test RestaurantCarol.Tests
```

The GitHub Actions workflow `.github/workflows/ci.yml` builds the API and the Blazor client and runs the tests on every push and pull request to `main`.
