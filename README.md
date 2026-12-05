# VictimStatistics

VictimStatistics is an ASP.NET Core web application for registering and managing records classified as martyrs, missing persons, or prisoners. It provides public registration flows and administrative case management, including updates, review, and data export.

The application uses Entity Framework Core with table-per-type (TPT) mapping for status-specific records, alongside shared victim and family data.

## Configuration

`ConnectionStrings:DefaultConnection` is intentionally empty in the checked-in settings. Configure `ConnectionStrings__DefaultConnection` through a local environment variable or .NET User Secrets before running the application. Do not commit credentials or production database targets.

Identity seeding is disabled by default. If you explicitly enable it for an isolated environment, set `Diagnostics__SkipIdentitySeed=false` and provide `AdminSeed__Password` through a secure local configuration source. Never commit that password, and do not enable automatic seeding in production.
