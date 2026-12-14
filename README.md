# Restaurant Carol App

![App Demo](RestaurantCarol.Client/wwwroot/images/clientVideo.mp4)

A restaurant ordering and management web app built with **.NET 8**: an **ASP.NET Core REST API**, a **Blazor WebAssembly** client and a small **ASP.NET Core** host (`RestaurantCarol.Web`) that serves the client with security headers. Both use the same SQL Server database. The whole application (UI, code, database schema and data) is in English and prices are shown in **RON**.

The UI is written only with **MudBlazor** components (MudBlazor 9.7, dark theme in `RestaurantCarol.Client/Layout/CarolTheme.cs`): the `.razor` files contain no raw HTML elements. Global styles are in `wwwroot/css`, one file per area: `app.css` (colours, page backgrounds), `components.css` (cards, tables, dialogs, cart), `circles.css` (round pictures), `carousel.css` (home page slideshow), `menu.css` (menu header and search), `points.css` (loyalty points window, falling coins), `staff.css` (menu management) and `responsive.css` (tablets, phones, reduced motion). The only HTML file is `wwwroot/index.html`, the host page that loads the WebAssembly app (and shows the loading screen).

## Roles and scenarios (web)

| Role | What they can do |
|---|---|
| **Guest** | Browse the menu by category, search, filter out allergens, see dish details and nutrition values, fill a cart. |
| **Customer** | Everything a guest can, plus: place an order (checkout in a window over the menu, with server-side price calculation), manage delivery addresses, track orders and cancel them until they leave the kitchen, earn loyalty points. |
| **Chef** | Only the **Kitchen**: see the active orders and move them forward (*Registered → Preparing → Out for delivery*); see the low-stock dishes. |
| **Delivery driver** | Only **Deliveries**: see the orders that are out for delivery (address, phone) and confirm the delivery. |
| **Manager** | Only the **Dashboard**, the **Menu** and the **Activity log**: all orders, read only (active or full history; moving them forward is the chef's job), daily statistics, low-stock report; add, edit and delete dishes, categories and images; the users' activity. |

Pricing rules (configurable in `appsettings.json`, section `Orders`):
- 5% discount if the food costs at least 200 RON **or** the customer has at least 3 delivered orders in the last 30 days;
- 15 RON delivery when the order (after discount) is under 100 RON, otherwise free;
- 1 loyalty point for every 10 RON paid, added when the order is **delivered**;
- from 50 points the customer can press **Redeem** at checkout: every point takes 0.50 RON off the food (`PointValue`, `MinPointsToRedeem`). All the points are used, up to the value of the food (the delivery is still paid and never gets added because of the points); the rest stay in the account. A cancelled order gives its points back. The database checks the points again when the order is saved, with a lock on the customer, so the same points cannot be used by two orders at once.

A click on the points in the top left of the menu opens a window with the customer's points, what they are worth and how they are earned and used (with a short rain of falling coins).

Prices are always read from the database on the server: the browser only sends dish ids and quantities.

Stock is **reserved when an order is placed** and released if the order is cancelled, so two orders cannot both get the last portions.

Every order row is a single dish (there are no combo menus / packages of dishes). Categories can be added from the manager's Menu page.

## Architecture

The solution is split into layers; each layer depends only on the layers below it (no circular references):

```
RestaurantCarol.Web             Site host: serves the Blazor client with HTTP security headers and .htaccess rules
RestaurantCarol.Client          Blazor WebAssembly UI built with MudBlazor (pages, components, typed HTTP clients)
        │  HTTP + JSON, JWT in the Authorization header
RestaurantCarol.API             Controllers only (HTTP, roles); wires the layers together in Program.cs
RestaurantCarol.Infrastructure  Cross-cutting: JWT, BCrypt, exception middleware, Envelope, activity log, security, image upload
RestaurantCarol.Application     Business logic: Context classes (AuthContext, MenuContext, AddressContext, OrderContext),
                                price calculation, DTO mapping
RestaurantCarol.Gateway         Repositories (ADO.NET, stored procedures only); turns SQL errors into business exceptions
RestaurantCarol.Persistence     The connection to SQL Server
RestaurantCarol.Domain          Entities, enums, gateway interfaces, business exceptions (no dependencies)
RestaurantCarol.Shared          DTOs shared by API and Client (same validation attributes on both sides)
```

Project references:

- Domain → (nothing)
- Persistence → Domain
- Gateway → Domain, Persistence
- Application → Domain, Shared
- Infrastructure → Application, Domain, Shared
- API → all of the above

The Application layer does not know SQL Server or ASP.NET. It works with the Domain interfaces (`IMenuRepository`, `IOrderRepository`…), and the Gateway implements them. Every layer registers its own services in a `ServiceCollectionExtensions` class:

```csharp
builder.Services
    .AddPersistenceServices()
    .AddGatewayServices()
    .AddApplicationServices(builder.Configuration)
    .AddInfrastructureServices();
```

### API responses: the Envelope

Every response of the API has the same shape (`Infrastructure/ResponseHandling/Envelope.cs`), on success and on error:

```json
{ "result": { "id": 5, "text": "AFI Brasov", "isDefault": true }, "errorMessage": null, "timeGenerated": "2026-12-12T19:51:51Z" }
{ "result": null, "errorMessage": "The address does not exist.", "timeGenerated": "2026-12-12T19:51:51Z" }
```

The HTTP status code still says what happened (200, 400, 401, 403, 404, 429, 500).

- Controllers answer with `this.OkEnvelope(data)` / `this.ErrorEnvelope(message, statusCode)`; operations without data (delete, set default) return an empty envelope.
- The errors that do not reach a controller use the same envelope: business exceptions (`ExceptionHandlingMiddleware`), invalid requests (`EnvelopeValidation`, instead of the default ProblemDetails), missing token / wrong role (JWT events in `Program.cs`), CSRF blocks, too many requests (429) and the bodiless answers of ASP.NET Core on `/api` such as an unknown address (404), a wrong method (405) or a body that is not JSON (415) (`EnvelopeStatusCodePages`).
- In the client, `ApiEnvelope<T>` reads the envelope: `ApiClientBase` takes the data from `result` and shows `errorMessage` to the user, so the pages never parse JSON themselves.
- `EnvelopeTests.cs` checks both sides: the server's envelope is read correctly by the client's HTTP clients.

Security notes:
- passwords are hashed with BCrypt; new accounts are always created as *Customer* (the role is not taken from the request);
- every endpoint checks the role on the server (`[Authorize(Roles = ...)]`); customers can only see and change their own orders and addresses;
- the client removes an expired token and treats the user as signed out.

## Database

SQL Server 2017 or newer (the scripts use `STRING_AGG` and `CREATE OR ALTER`). The schema is in Third Normal Form: totals, loyalty points and the default address are not stored twice; they are computed from the data they depend on (views `LoyaltyPoints`, `OrderDetails`). All data access goes through stored procedures; placing an order, changing its status and deleting a dish run inside transactions.

### New database
Run the scripts from the `Database` folder in this order (SSMS or `sqlcmd`):

1. `01_CreateTables.sql` – creates the database and the tables
2. `02_TableTypes.sql` – table types used as procedure parameters
3. `03_StoredProcedures.sql` – views and stored procedures
4. `04_SeedData.sql` – test data (optional)

### Database created before the "Redeem points" feature
Back it up, then run `06_LoyaltyPointsRedeem.sql` (adds the `PointsRedeemed` column to `CustomerOrder`) and `03_StoredProcedures.sql` again.

### Database created before the combo menus were removed
Back it up, then run `07_RemoveComboMenus.sql` and `03_StoredProcedures.sql` again. Script 07 deletes the orders that contain a combo menu, drops the `Menu` and `MenuDish` tables, the `OrderItem.MenuId` column and the `AddMenu` / `GetMenusByCategory` procedures. The "Turkish Menu" category is a normal category of dishes and is not affected. A loyalty points balance never goes below 0 (if deleted orders had given points that were already used).

### Existing database (created with the old Romanian schema)
Back it up, then run `01_CreateTables.sql`, `05_MigrateFromRomanianSchema.sql`, `02_TableTypes.sql` and `03_StoredProcedures.sql`. The migration copies every row into the new English tables (translating roles, order statuses, category types and the menu texts), then drops the old tables, views, procedures and table types. It runs in a single transaction: if anything fails, nothing is changed.

### Test accounts (created by `04_SeedData.sql`)

| Role | Email | Password |
|---|---|---|
| Customer | customer@carol.ro | Customer123! |
| Chef | chef@carol.ro | Chef123! |
| Manager | manager@carol.ro | Manager123! |
| Delivery driver | driver1@carol.ro, driver2@carol.ro | Driver123! |

## How to Run

**Requirements:** Visual Studio 2022, .NET 8 SDK, SQL Server (SQLEXPRESS or any local instance)

1. Clone the repo.
2. Create the database (see above).
3. Update the connection string `RestaurantDB` in `RestaurantCarol.API/appsettings.json` with your SQL Server instance name.
4. The JWT signing key for development is in `RestaurantCarol.API/appsettings.Development.json`. For any other environment set `Jwt__Key` (at least 32 characters) as an environment variable or user secret; the API refuses to start without it.
5. Set multiple startup projects in Visual Studio: `RestaurantCarol.API` (profile **https**) and `RestaurantCarol.Web`, then press F5. `RestaurantCarol.Web` serves the Blazor client at https://localhost:7284 with the security headers and `.htaccess` rules; the client expects the API at `https://localhost:7243/` (setting `ApiBaseUrl`). (`RestaurantCarol.Client` can still be started alone, but without the HTTP security headers.)
6. Login and registration use Google reCAPTCHA v2. `appsettings.json` contains Google's official **test keys** (the box shows "for testing purposes only" and accepts every answer). For real keys create a *reCAPTCHA v2 → "I'm not a robot"* site at https://www.google.com/recaptcha/admin with the domain `localhost`, put the site key in `Recaptcha:SiteKey` and the secret key in user secrets: `dotnet user-secrets set "Recaptcha:SecretKey" "<secret>" --project RestaurantCarol.API`.

## Tests and CI

`RestaurantCarol.Tests` (xUnit) covers the order pricing rules (`OrderPricingCalculator`), the shopping cart (`CartService`), the mapping of exceptions to HTTP status codes (`ExceptionHandlingMiddleware`), the API's response envelope on server and client (`EnvelopeTests`) and the security rules (`SecurityTests`, `HardeningTests`). Run them with:

```
dotnet test RestaurantCarol.Tests
```

The GitHub Actions workflow `.github/workflows/ci.yml` builds the API, the Blazor client and the site host and runs the tests on every push and pull request to `main`.

## Activity log

Every API request is written to `RestaurantCarol.API/logs/activity-YYYYMMDD.log` (one file per day, kept for 30 days): who made it (email and role, or guest), the method and address, the HTTP status and the duration. Logins (successful and failed), new accounts, placed orders and online payments get their own entries. Warnings and errors also go to `logs/errors-YYYYMMDD.log`. The manager can read and search the log from the site, on the **Activity log** page (`/logs`), as a table: time, who, what they did in plain words (e.g. *Placed an order*) and the result (*Done* / *Refused* / *Error*, with the reason in words, e.g. *Not allowed for this role*). Page views (loading the menu, opening a page) are hidden unless the manager turns them on. Logging uses Serilog.

## Online payments (Stripe, test mode)

The cart is saved in the browser (`localStorage`, `CartStorage.cs`), so it is still there when the site is closed and opened again; when the menu loads, the saved items get the current prices and stock (dishes that are gone are removed), and logging out empties it. The home page carousel shows the **Most Popular** dishes (the most ordered ones, from the API); without the API it shows a few fixed pictures.

At checkout the customer chooses cash on delivery or card. Card payments go through Stripe Checkout: the API computes the total, sends the customer to Stripe's payment page and, when they come back, checks the payment directly with Stripe before saving the order. A payment creates at most one order (unique index on `CustomerOrder.StripePaymentId`). If the order cannot be saved after payment (stock ran out) or a paid order is cancelled, the money is refunded automatically.

Setup (test mode, no real money):
1. Create a free account at https://dashboard.stripe.com and copy the **secret test key** (`sk_test_...`) from Developers → API keys.
2. Store it as a user secret (it is never committed):
   ```
   dotnet user-secrets set "Stripe:SecretKey" "sk_test_..." --project RestaurantCarol.API
   ```
3. Restart the API. Pay with the test card `4242 4242 4242 4242`, any future expiry date and any CVC.

Without a key the site still works; the card option answers that online payment is unavailable.

## Hosting and SEO

The workflow `.github/workflows/deploy-pages.yml` publishes the Blazor client to GitHub Pages on every push to `main`: https://andreiser12.github.io/Restaurant-Carol-App/ (enable it once in Settings → Pages → Source: GitHub Actions). The online version contains the pages, images and carousel; the API and the SQL Server database run locally, so menu data, accounts and orders work only when the app is run locally.

`index.html` has a description, keywords, canonical address and Open Graph tags; `robots.txt` and `sitemap.xml` are in `wwwroot`. Check the score with Chrome DevTools → Lighthouse → category SEO.

## Security

| Threat | Protection | Where |
|---|---|---|
| **CSRF** | The JWT travels in the `Authorization` header, never in a cookie, so a foreign site cannot make the browser send it. In addition, every modifying request (POST/PUT/PATCH/DELETE) must come from an allowed origin (`Origin`/`Referer` check), and CORS only allows the listed sites (`Cors:AllowedOrigins`). | `Infrastructure/Security/CsrfProtectionMiddleware.cs`, `Program.cs` |
| **XSS** | Blazor HTML-encodes all displayed text (the project never renders raw HTML). Free-text inputs (names, addresses, dish name and description) reject `<` and `>` with the `[NoHtml]` attribute, in the browser and on the server. The site has a Content-Security-Policy (only its own scripts, no inline scripts); API responses carry `Content-Security-Policy: default-src 'none'` and `X-Content-Type-Options: nosniff`. | `Shared/Validation/NoHtmlAttribute.cs`, `wwwroot/index.html`, `Infrastructure/Security/SecurityHeadersMiddleware.cs` |
| **SQL injection** | All database access goes through stored procedures with typed `SqlParameter`s (`CommandType.StoredProcedure`); user input is never concatenated into SQL, and the procedures use no dynamic SQL. | `Gateway/Repositories/*`, `Database/03_StoredProcedures.sql` |
| **File size** | Dish images (manager, *Menu management*) are limited to **12 MB**: checked in the browser, by the server before reading the request (`RequestSizeLimit`) and exactly on the file. | `Shared/Validation/FileUploadRules.cs`, `MenuController.UploadDishImage` |
| **File extensions** | Only `.jpg`, `.jpeg`, `.png`, `.webp` are accepted (allow-list). The server also checks the file's binary signature, so an `.exe` renamed to `.png` is rejected. Uploaded files get a new random name and are served only from `/uploads`. | `Infrastructure/Security/ImageFileValidator.cs`, `Infrastructure/FileStorage/ImageUploadService.cs` |
| **Rate limiting** | Each client (IP address) may make at most **100 API requests per minute**. Further requests are blocked until the minute ends: `429 Too Many Requests` with a `Retry-After` header. Static files (dish images) are not counted. | `Infrastructure/Security/RateLimitingSetup.cs` |
| **CAPTCHA** | Login and registration require the Google reCAPTCHA v2 "I'm not a robot" box. The token is verified by the API with Google (`siteverify`) before the password is checked, so bots cannot try passwords or create accounts in bulk. | `Components/Captcha.razor`, `wwwroot/js/recaptcha.js`, `Gateway/Captcha/RecaptchaVerifier.cs`, `AuthController` |
| **Steganography** | An uploaded image is never stored as received: it is decoded to pixels and rebuilt (ImageSharp). This removes data appended after the end of the image, all metadata (EXIF, XMP, IPTC, text chunks) and messages hidden in the least significant bit of each colour (those bits are randomized: invisible, at most 1/255 difference). Images larger than 6000×6000 or that cannot be decoded are rejected. | `Infrastructure/Security/ImageSanitizer.cs`, `Infrastructure/FileStorage/ImageUploadService.cs` |
| **Security headers** | `RestaurantCarol.Web` sends `Content-Security-Policy`, `Strict-Transport-Security`, `X-Frame-Options`, `X-Content-Type-Options`, `Referrer-Policy`, `Permissions-Policy` and `Cross-Origin-Opener-Policy` on every response, and hides the `Server` header (check with the Security Headers Inspector extension on https://localhost:7284). The API sends its own strict set. | `Web/SiteSecurityHeadersMiddleware.cs`, `Infrastructure/Security/SecurityHeadersMiddleware.cs` |
| **.htaccess** | `RestaurantCarol.Web/.htaccess` and `RestaurantCarol.API/.htaccess` contain Apache `mod_rewrite` rules, loaded at startup with `AddApacheModRewrite`: hidden files (`.git`, `.env`), source code, configuration, backups and logs return **403**; in `/uploads` only images can be read. | `Web/.htaccess`, `API/.htaccess` |

Rejected uploads, cleaned images, failed CAPTCHAs, blocked CSRF attempts and rate-limited clients are also written to the activity log. The tests in `RestaurantCarol.Tests/SecurityTests.cs` and `HardeningTests.cs` cover these rules.

GitHub Pages cannot send custom HTTP headers, so the online copy only has the CSP from `index.html`; the security headers are evaluated on the locally run `RestaurantCarol.Web`.

