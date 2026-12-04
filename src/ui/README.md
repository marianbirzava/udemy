# Approval Workflow UI

Angular frontend for creating, viewing, editing, and deleting quote records through the approval-workflow API.

## Run locally

Start the .NET API from the repository root:

```bash
dotnet run --project src/approval/approval-workflow.csproj
```

Use Node.js 22.22.3+ (22.x), 24.15.0+ (24.x), or 26+. In another terminal, install the UI dependencies and start Angular:

```bash
cd src/ui
npm install
npm start
```

Open [http://localhost:4200](http://localhost:4200). The API must be available at `http://localhost:3000/api`; sign in with the API's demo credentials `user` / `pass`.

## Build and tests

```bash
npm run build
npm test -- --watch=false
```
