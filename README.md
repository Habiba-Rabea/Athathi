# Athathi

Multi-vendor furniture marketplace built with ASP.NET Core MVC, EF Core and SQL Server.

## Requirements
- .NET 10 SDK (or newer 10.0.x feature band)
- SQL Server / LocalDB

## Run locally
```bash
cd src/Athathi
dotnet tool restore
dotnet restore
dotnet ef migrations add InitialIdentity --output-dir Data/Migrations
dotnet ef database update
dotnet run
```

## Layout
- `src/` the MVC project (Areas: Admin, Vendor, Customer)
- `tests/` unit and integration tests
- `docs/` ERD, mapping, requirements, system design, API notes

## Payments (Paymob, cards only)
Setup, callbacks, migration and the full payment flow: [docs/Payments-Paymob.md](docs/Payments-Paymob.md).
