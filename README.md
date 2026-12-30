# Diyarak Platform

**Diyarak** (ديارك) is a modular platform for the Syrian real-estate and construction sector, built with .NET 10 and Next.js 16. It provides a full-stack solution for property listings, agency management, contractor directories, and market analytics.

## Features

### Market & Listings
- Property and listing management with photo uploads and metadata stripping
- Published listing search with pagination, ETag caching, and map-area queries
- Listing moderation (reports, admin suspend/reinstate)
- Bulk CSV import for agencies
- Favorites and saved searches with alert notifications

### Agencies & Professionals
- Agency pages with verification workflow
- Contractor directory with specialties
- Off-plan project listings tied to agencies
- Publisher statistics and analytics

### Monetization
- Agency packages and featured listings
- Local payment integration

### Authentication & Security
- Sign-in with a code sent by email, through any SMTP server
- JWT Bearer authentication with refresh token rotation
- Rate limiting (global and per-endpoint)
- HSTS, security headers, CORS
- API versioning (header/query string)

### Infrastructure
- Response compression (Brotli + gzip)
- Output caching for public endpoints
- Structured request logging with severity levels
- Health checks (liveness, readiness, database)
- OpenAPI documentation with tags and summaries
- Graceful shutdown with 30-second timeout
- Meziantou.Analyzer for code quality enforcement

### Portal
- Next.js 16 Arabic RTL portal with SSR
- Home page, search, listing detail
- Publisher dashboard (login, my listings, create, photos, publish)
- PWA support

## Tech Stack

| Layer | Technology |
|-------|-----------|
| Backend | .NET 10, ASP.NET Core Minimal APIs |
| Frontend | Next.js 16, React, TypeScript |
| Database | PostgreSQL 17 (EF Core, Npgsql) |
| Auth | JWT Bearer, email code |
| Architecture | DDD, Modular Monolith, Result Pattern |

## Quick Start

```bash
# Start local PostgreSQL
docker compose -f deploy/compose.dev.yaml up -d

# Build and test
dotnet restore Diyarak.Platform.All.sln
dotnet build Diyarak.Platform.All.sln -c Release --no-restore
dotnet test Diyarak.Platform.All.sln -c Release --no-build
```

## Solutions

- `Diyarak.Platform.Foundation.sln` — foundation libraries and their tests.
- `Diyarak.Platform.All.sln` — all projects including architecture tests.

## Repository Structure

```text
src/
|-- Foundation/      Cross-cutting abstractions and building blocks
|-- Core/            Platform identity and shared kernel
|-- Modules/         Domain models (Property, Listing, Company)
|-- Application/     Use cases and application services
|-- Integrations/    Infrastructure (PostgreSQL, storage, messaging)
|-- Hosts/           API host and frontend portal
`-- Frontend/        Next.js portal and web apps

tests/               2,384 tests across 16 projects
deploy/              Dockerfiles and compose files
```

## API Endpoints

The API exposes 17 endpoint groups organized by domain:

- **Listings** — CRUD, publish, search, contact
- **Properties** — create, update, list owned
- **Photos** — upload, delete, list by listing
- **Agencies** — registration, verification, management
- **Contractors** — directory with specialties
- **Off-Plan Projects** — agency-tied project listings
- **Favorites** — save/unsave listings
- **Saved Searches** — alerts for new matches
- **Statistics** — publisher analytics
- **Reviews** — contractor/agency reviews
- **Price Reports** — area price analytics
- **Bulk Import** — CSV listing import
- **Payments** — package purchases
- **Moderation** — admin tools
- **Authentication** — sign-in with a code sent by email

OpenAPI documentation is available at `/openapi/v1.json`.

## Important Deployment Note

The included compose files are for **local development**, not production deployment. Production infrastructure requires environment-specific security, backups, observability, capacity planning, and legal review.
