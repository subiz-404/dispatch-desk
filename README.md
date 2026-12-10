# Dispatch Desk
Angular 21 / ASP.NET Core 8 / EF Core SQLite. Small local prototype.

## Run
Install .NET 8 SDK and Node 22.12+ (or Node 20.19+). From this folder, open two terminals:

```sh
dotnet run --project backend/Dispatch.csproj --urls http://localhost:5080
```
```sh
cd frontend
npm install
npm start
```
Open http://localhost:4200. Swagger: http://localhost:5080/swagger. Angular's development proxy forwards /api; no CORS setup required. SQLite creates and seeds dispatch.db in the backend process working directory. Stop the backend and delete that file to reset sample data. Times are stored in UTC and displayed in browser local time.

## Tests
`dotnet test tests/Dispatch.Tests.csproj` runs focused rule tests. `cd frontend && npm run build` checks the Angular build. See TEST-CASES.md for manual API and UI scenarios.

## API
- GET /api/desk: coherent snapshot of drivers and deliveries, calculated risk, late-first sorting.
- GET /api/deliveries/{id}/history: ordered assignment events.
- PUT /api/deliveries/{id}/assignment: {driverId, version}.
- PUT /api/deliveries/{id}/status: {status, version}; InTransit or Delivered.
- PUT /api/drivers/{id}/availability: {available, version}.

Writes return 409 for business conflicts or stale versions, 404 for missing target, 400 for unknown driver. Assignment and history commit together. DriverId retains final driver; nullable ActiveDriverId has a unique index to enforce one active job. SQLite write transactions serialize availability checks and assignment writes; version tokens reject stale delivery/driver writes. Polling uses switchMap to discard superseded reads and retains last successful snapshot on failure. No automatic write retries.

## Scope and limitations
No authentication, full audit, cancellation, routing, notifications, production deployment, migrations or pagination. Driver availability is manually toggled for demonstration. Risk is heuristic, not a predictive ETA. SQLite is for local use; scale with indexed server-side queries, pagination, a production database and push invalidation if needed. History records assignment changes only, not actor identity or status changes. A delivered job may still display its historical driver's current name. Seed data uses relative times at first startup.

## AI and verification
AI generated the implementation, tests and documentation from the supplied exercise. The candidate should review, run and adapt it before submission and describe actual changes/verification. The generation environment lacked the .NET SDK; end-to-end execution and package restore were not verified. No claim of a measured 90–120 minute candidate time box is made.
