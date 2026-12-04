# approval-workflow

Minimal ASP.NET Core (.NET 10) approval-workflow API prototype. Quote CRUD and workflow actions require a bearer token from the demo login endpoint. State-specific handlers evaluate actions, while configured transitions supply role and comment rules.

## Run

```
dotnet run
```

Quotes are persisted in SQLite at `../approval.Data/App_Data/approval.db` by default. Override the database location with `Database:Path`.
Sign in through `POST /api/login` with the demo credentials `user` / `pass` to obtain the bearer token used by quote endpoints.

The server starts on port `3000` (override with the `PORT` environment variable) and exposes:

- `GET /api/quotes` (requires `Authorization: Bearer <token>`)
- `GET /api/quotes/{id}` (requires `Authorization: Bearer <token>`)
- `POST /api/quotes` (requires `Authorization: Bearer <token>`)
- `PUT /api/quotes/{id}` (requires `Authorization: Bearer <token>`)
- `DELETE /api/quotes/{id}` (requires `Authorization: Bearer <token>`)
- `POST /api/quotes/{id}/actions/{action}` (requires `Authorization: Bearer <token>`)
- `POST /api/login`
- `GET /api/protected` (requires `Authorization: Bearer <token>`)
- `GET /api/admin` (requires `Authorization: Bearer <token>` with an admin role)

Quote-state transitions are configured in [quote-state-transitions.json](quote-state-transitions.json). Changes apply after restarting the server.

Workflow actions create one open role task at a time and write successful or rejected attempts to SQLite. Requester identity and roles come from the authenticated principal; approval-chain role codes remain server-managed. With no reviewer roles on the quote, submission creates an approver task directly. The prototype has no Graph/reporting-line route resolver, so resubmission reuses the quote's saved approval-chain role codes.

Each action has a dedicated path segment: `submit`, `agree`, `disagree`, `resubmit`, `recall`, `cancel`, `approve`, or `reject`. These endpoints accept only the quote ID. Because they do not accept comments, actions configured to require a comment (`disagree`, `cancel`, and `reject`) are rejected by workflow validation.

See [quote-workflow.http](quote-workflow.http) for a sample login, create, submit, and recall flow.

See [docs/openapi.yaml](docs/openapi.yaml) for the full API contract.
