# Repository Guidance

## Build, test, and lint

The .NET 10 solution is [src/approval-workflow.slnx](../src/approval-workflow.slnx):

```bash
dotnet restore src/approval-workflow.slnx
dotnet build src/approval-workflow.slnx
dotnet test src/approval-workflow.slnx
```

Run one xUnit test with a VSTest filter:

```bash
dotnet test src/approval-workflow.slnx --filter "FullyQualifiedName~ApprovalWorkflow.Tests.SqliteDatabaseTests.OrdersPersistAndCanBeUpdatedAcrossDatabaseInstances"
```

Other useful focused filters use the test class or method name:

```bash
dotnet test src/approval-workflow.slnx --filter "FullyQualifiedName~ApprovalWorkflow.Tests.QuotesControllerTests"
dotnet test src/approval-workflow.slnx --filter "FullyQualifiedName~ApprovalWorkflow.Tests.StateTransitionServiceTests.GetPossibleTransitionsReturnsConfiguredActionsForCurrentState"
```

Run the backend:

```bash
dotnet run --project src/approval/approval-workflow.csproj
```

The Angular UI runs separately:

```bash
cd src/ui
npm install
npm start
```

Run Angular UI tests with `npm test -- --watch=false`. The API defaults to port `3000` and the UI to `4200`. There is no configured linter.
The Git pre-push hook runs the full .NET solution tests; enable it with `git config core.hooksPath .githooks`.

## Architecture

- The solution contains the ASP.NET Core backend, the `approval.Data` model project, and the xUnit test project. [src/approval/Program.cs](../src/approval/Program.cs) wires MVC controllers, JSON options, CORS, the SQLite database, and the `PORT` setting.
- The ASP.NET Core project is the runtime composition root. Controllers depend on `SqliteQuoteRepository`; the repository and generic state-transition service are registered as singleton services in `Program.cs`.
- The browser UI is a standalone Angular application in [src/ui/](../src/ui/). Its auth and quote services call the backend API on port `3000`; Angular serves it on port `4200`.
- The API contract is in [src/approval/docs/openapi.yaml](../src/approval/docs/openapi.yaml). Keep controller routes and response shapes aligned with it.
- Quote CRUD endpoints in `QuotesController` require the configured bearer authentication scheme. The requester ID and workflow metadata are assigned or preserved by the server, not trusted from quote request bodies.
- Shared domain types live in [src/approval.Data/Models/](../src/approval.Data/Models/), and are referenced by the backend and tests through the `approval_workflow.Data.Models` namespace.
- Legacy menu/order models and SQLite persistence tests remain, but their API controllers have been removed. `OrderStatus` values are delivery statuses, not approval-workflow states. The target product requirements are in [the MI Delegation of Authority document](<../src/MI DoA project support requirements 2026-11-29_2213.docx>); the first-release request lifecycle is diagrammed in [approval-state-diagram.md](../src/approval/docs/approval-state-diagram.md).
- The requirements target React with Nova, ASP.NET Core on .NET 10, Azure SQL, Entra ID sign-in, Microsoft Graph reporting lines, and OneStream monthly exchange rates. The current static UI, SQLite store, and demonstration authentication are prototype implementations, not the target production integrations.

## Key conventions

- Controller routes are under `/api`. Responses use `{ success, data, message }` for success and commonly `{ success, error, message }` for failures. JSON is camel-cased and enums serialize as strings.
- `SqliteQuoteRepository` is registered as a singleton and persists quotes in SQLite at `App_Data/approval.db`, configured by `Database:Path`. The legacy `SqliteDatabase` remains only for its data-layer tests and is not registered by the API.
- Shared models, including `Quote` and the existing order/menu types, live under [src/approval.Data/Models/](../src/approval.Data/Models/) in the `approval_workflow.Data.Models` namespace.
- The existing authentication uses hard-coded demo credentials and a token. Do not treat it as production authentication; the requirements call for Entra ID SSO.
- For the target workflow, model requests and tasks as guarded finite state machines. Validate state, actor role, and date-valid configuration before any transition; update a request and its tasks atomically, and keep an immutable audit record for every action. Invalid actions must leave workflow state unchanged.
- Keep the authority matrix, categories, process definitions, organisation, named positions, and policy text in dated/versioned configuration data. Snapshot the requester’s reporting chain at submission and resolve each role holder when that task opens, as required by the specification.
- Quote-state transition candidates and their role and comment metadata are defined in [quote-state-transitions.json](../src/approval/quote-state-transitions.json), using the `QuoteAction` enum. The backend validates and loads this file at startup; config edits apply after a restart. The generic transition service exposes candidates only—the workflow handler must evaluate business conditions and enforce authorization.
- State-transition configuration uses exact, case-sensitive enum names. `StateTransitionService` rejects unknown states, unknown actions, duplicate state/action/target entries, missing roles, and invalid comment limits at startup.
- The requirements define the first release. Do not add post-release features such as withdrawing an approval, expiry, or voiding an approved request unless the scope changes.
- Preserve the existing four-space C# indentation, camel-case API JSON, and string-valued status enums.
- Commit messages must include a relevant emoji and end with an emoji, as specified in [copilot-commit-message-instructions.md](copilot-commit-message-instructions.md).