# Repository Guidance

## Build, test, and lint

Node 22.8.0 is the baseline for the repository scripts and session hook. If the root [test.ts](../../test.ts) sample is restored or used, run it with native type stripping:

```bash
node --experimental-strip-types --disable-warning=ExperimentalWarning test.ts
```

There is no test runner or linter for `test.ts`. To exercise only `sum`, invoke or edit `sum(a, b)`; there is no separate test file or test selector.

The Awesome Pizza backend and UI are separate applications. The backend requires the .NET 10 SDK; .NET 8 or lower cannot build the project. Start only one backend because the implementations share port `3000`.

```bash
# Build the .NET backend
cd src/dotnet
dotnet build

# Run the .NET backend
dotnet run

# Build/run checks for the backend with a clean start
dotnet clean
dotnet build
```

The backend's xUnit tests are in [src/dotnet.Tests/](../../src/dotnet.Tests/). Run the full test project or select an individual test:

```bash
dotnet test src/dotnet.Tests/dotnet.Tests.csproj
dotnet test src/dotnet.Tests/dotnet.Tests.csproj --filter FullyQualifiedName~MenuControllerTests.GetDailyMenu_ReturnsSuccessAndMenuEntries
```

There is no .NET linter configuration.

```bash
# Install and run the static frontend
cd src/ui
npm install
npm start
```

The UI is Node ESM and is served at `http://localhost:3001`. `npm test` is a placeholder that intentionally exits with "no test specified"; it is not a usable test suite.

The normal local stack is the .NET backend on `3000` plus the UI on `3001`:

```bash
cd src/dotnet && dotnet run
cd src/ui && npm start
```

Run the session-hook smoke check from the repository root:

```bash
cd .github/hooks && node scripts/node-version.js
```

## Architecture

- [test.ts](../../test.ts) is the root Node TypeScript example when present: it contains a greeting and the typed `sum(a, b)` function. [.vscode/launch.json](../../.vscode/launch.json) is configured to run it with Node's native type stripping.
- [src/dotnet/Program.cs](../../src/dotnet/Program.cs) configures the ASP.NET Core host, binds to `PORT` (default `3000`), registers the singleton in-memory database, enables camel-case JSON and string enum conversion, and applies CORS.
- The backend uses MVC controllers under [src/dotnet/Controllers/](../../src/dotnet/Controllers/), DTOs under [src/dotnet/Dto/](../../src/dotnet/Dto/), domain models under [src/dotnet/Models/](../../src/dotnet/Models/), and [src/dotnet/Database/InMemoryDatabase.cs](../../src/dotnet/Database/InMemoryDatabase.cs) as the data store.
- The API contract is defined in [src/dotnet/docs/openapi.yaml](../../src/dotnet/docs/openapi.yaml). The UI and backend must remain aligned with its `/api` routes and response shapes.
- [src/dotnet.Tests/](../../src/dotnet.Tests/) contains xUnit unit tests and references the backend project directly.
- [src/ui/src/start.js](../../src/ui/src/start.js) is a static Node HTTP server for [src/ui/src/website/](../../src/ui/src/website). The browser calls `http://localhost:3000/api` directly from each page script.
- The same backend API is also implemented in other language folders mentioned in [src/README.md](../../src/README.md), but only the .NET implementation is present in this workspace snapshot.

## Key conventions

- Keep root executable TypeScript in [test.ts](../../test.ts) unless the project structure is intentionally expanded. Preserve 4-space indentation and semicolon-terminated statements.
- Keep controller routes under `/api`: menu routes use `MenuController`, order routes use `OrderController`, and authentication/routes use `AuthController`.
- API success responses use a `{ success, data, message }` envelope; failures commonly use `{ success, error, message }`. Preserve these shapes when changing controllers or UI consumers.
- `InMemoryDatabase` is a singleton registered through ASP.NET dependency injection. Data and order changes reset whenever the backend process restarts.
- Serialize enum values as strings. `OrderStatus` values are `RECEIVED`, `DELIVERING`, `DELIVERED`, and `CANCELED`.
- Authentication is deliberately demonstration-only: the login credentials are `user` / `pass`, and the hardcoded admin token is not suitable for production use. Protected requests use `Authorization: Bearer <token>`.
- The UI uses plain browser JavaScript and DOM APIs rather than a framework. Shared behavior is mostly page-local in `script.js`, `login.js`, and `protected.js`; theme state is stored in `localStorage`.
- Static menu image fields point to `assets/origs/...`; add or rename assets consistently with the database entries and [src/ui/src/website/assets/](../../src/ui/src/website/assets/).
- The `.github/hooks/node-hook.json` hook must retain `cwd: ".github/hooks"` with `command: "node scripts/node-version.js"`. The hook implementation emits the active Node version as session context.
- Commit messages must include a relevant emoji and an emoji at the end, as specified in [.github/copilot-commit-message-instructions.md](../../.github/copilot-commit-message-instructions.md).

## Response conventions

Answer requested questions directly, include a joke after the main answer, and end the response with `Good job! #beaman`.