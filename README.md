# ClinicFlow — Smart Medical Clinic, Tele-Booking & Digital Vault

**ClinicFlow** is a full-stack, bilingual (**English `LTR` / Arabic `RTL`**) healthcare clinic booking, live queue telemetry, and digital medical vault platform built across **`.NET 10`**, **`Angular 22`**, and **`Flutter`** (`Android` + `Web`).

---

## Architecture Overview

```mermaid
flowchart LR
    Web["Angular 22 Web Portal<br/>(Patient · Doctor · Admin)"]
    Mobile["Flutter App<br/>(Android + Flutter Web)"]

    subgraph Server[".NET 10 Modular Monolith (Minimal APIs)"]
        Auth["Identity Module<br/>Dual Auth · Google OAuth · RBAC"]
        Dir["Directory Module<br/>Specialties · Doctors · Live Pulse"]
        Appt["Appointments Module<br/>SlotEngine · QR Check-In"]
        Rec["MedicalRecords Module<br/>Vitals · Rx · Private Attachments"]
        Outbox["Notifications + Hangfire<br/>Transactional Outbox"]
    end

    PG[("PostgreSQL 17<br/>EF Core + Dapper + Unique Slot Index")]
    Redis[("Redis 7<br/>Directory & Pulse Cache")]
    Cloud["Cloudinary / Private Local Vault<br/>(Magic-Byte Validated)"]

    Web -- "HttpOnly Cookies + SignalR" --> Server
    Mobile -- "Bearer JWT + WebSockets" --> Server
    Server --> PG
    Server --> Redis
    Rec --> Cloud
    Outbox --> PG
```

---

## Key Engineering & Security Highlights

- **Zero Double-Booking Concurrency Protection:** `SlotEngine` validates working days, slot alignment, and active overlap windows for both doctors and patients, backed by a PostgreSQL filtered unique index (`IX_Appointments_DoctorId_StartAtUtc`) returning `409 Conflict` under concurrent race conditions.
- **Live Pulse & Slot Engine (`GET /api/directory/pulse`):** Computes real-time clinic availability percentage, active specialists, open vs. booked slots across active schedules, and Redis-cached load telemetry powering the animated ECG pulse on Web and Mobile.
- **Real-Time SignalR Sync (`/hubs/clinic`):** Role-isolated WebSocket hub (`ClinicHub`) pushing live queue, appointment status, QR check-in, medical record, directory, and pulse updates instantaneously across Angular Web and Flutter (Android & Web).
- **Dual Authentication & Refresh Token Rotation:**
  - **Web (`Angular`):** `HttpOnly`, `Secure`, `SameSite=Lax` cookies with automatic single-flight `401` refresh and SWR cache isolation across sessions.
  - **Mobile (`Flutter`):** `Bearer` JWT + 48-byte CSPRNG refresh token rotation (`SHA-256` hashed in DB), atomic reuse detection, server-side revocation on logout, and `flutter_secure_storage` on Android.
  - **Google OAuth:** Verified `EmailVerified` claim, `GoogleSubjectId` binding, and active-user enforcement.
- **Strict RBAC & Private PHI Protection:**
  - Role-isolated policies (`PatientOnly`, `DoctorOnly`, `AdminOnly`): Admins manage clinic operations without accessing clinical records or patient bookings; Doctors manage queues, weekly schedules, vitals, diagnoses, prescriptions, and attachments.
  - **Magic-Byte File Validation & Private Medical Vault:** Uploaded lab reports (`PDF`, `PNG`, `JPG`, `WebP`) are verified by binary header signature, stored privately outside `wwwroot`, and streamed exclusively via IDOR-protected `/api/records/{id}/attachments/{attachmentId}/download` with security audit logging.
- **Bilingual Living Design System (`EN / AR`):** Continuous 30-second 3-phase *Living Linear-Gradient* (`Aurora Sage` -> `Velvet Ocean` -> `Warm Espresso`), SIL OFL 1.1 typography (`Outfit` + `Plus Jakarta Sans` / `Cairo` + `IBM Plex Sans Arabic`), custom Living-Glass selectors & date pickers, and instant `LTR / RTL` switching.

---

## Project Structure

| Path | Description |
| :--- | :--- |
| `ClinicFlow.Server/` | `.NET 10` Modular Monolith API, EF Core Migrations, Dapper, Hangfire, Serilog |
| `ClinicFlow.Tests/` | `xUnit` + `WebApplicationFactory` integration tests against PostgreSQL & Redis |
| `clinicflow.client/` | `Angular 22` SPA (Patient Portal, Doctor Console, Admin Dashboard) |
| `clinicflow_mobile/` | `Flutter` cross-platform patient app (`Android` + `Flutter Web`) |
| `docs/` | Design system specification (`DESIGN_SYSTEM.md`) and implementation checklist |
| `Dockerfile` | Multi-stage production container (`Node 22` + `.NET 10 SDK` + non-root `aspnet:10.0-alpine`) |
| `docker-compose.yml` | Local development infrastructure (`PostgreSQL 17` + `Redis 7`) |
| `docker-compose.prod.yml` | Full-stack production container deployment (`Postgres` + `Redis` + `ClinicFlow App`) |
| `.github/workflows/ci.yml` | Automated CI pipeline for `.NET`, `Angular`, `Flutter`, and `Docker` |

---

## Quick Start

### Option 1 — Full-Stack Production Container (Docker)

1. Copy `.env.example` to `.env` and update `POSTGRES_PASSWORD` and `JWT_SIGNING_KEY` (at least 32 characters):
   ```bash
   cp .env.example .env
   ```
2. Build and launch the complete stack (`PostgreSQL 17`, `Redis 7`, and `ClinicFlow.Server` serving the compiled `Angular 22` SPA):
   ```bash
   docker compose -f docker-compose.prod.yml up -d --build
   ```
3. Open **http://localhost:8080** (health probe at `GET /api/health`).

---

### Option 2 — Local Development

#### 1. Start Infrastructure (`PostgreSQL` & `Redis`)
```bash
docker compose up -d
```

#### 2. Run Backend & Web (`ClinicFlow.Server` + `clinicflow.client`)
```bash
# Terminal 1 — .NET 10 API (HTTPS :7037 / HTTP :5013)
dotnet run --project ClinicFlow.Server/ClinicFlow.Server.csproj --launch-profile https

# Terminal 2 — Angular 22 Dev Server (with API proxy)
cd clinicflow.client
npm install
npm start
```

#### 3. Run Flutter Mobile / Web (`clinicflow_mobile`)
```bash
# Optional helper on Windows: starts API + sets up adb reverse tcp:5013
./run-mobile-server.ps1

cd clinicflow_mobile
flutter pub get
flutter run          # Android device/emulator
flutter run -d chrome --web-port 5555   # Flutter Web
```

---

## Running Tests & Verification

```bash
# Backend xUnit Integration Tests (requires Docker Postgres & Redis from docker-compose.yml)
dotnet test ./ClinicFlow.Tests/ClinicFlow.Tests.csproj

# Angular Unit Tests & Production Build
cd clinicflow.client
npm test -- --watch=false
npm run build

# Flutter Static Analysis, Tests & APK
cd clinicflow_mobile
flutter analyze
flutter test
flutter build apk --debug
```

---

## Seeded Demo Accounts (Development / Demo Mode)

| Role | Email | Password | Portal Scope |
| :--- | :--- | :--- | :--- |
| **Patient** | `patient@clinicflow.dev` | `Patient123!` | Booking, QR Pass, Medical Vault, Notifications |
| **Doctor (Shared Portal)** | `layla@clinicflow.dev` | `Doctor123!` | Multi-doctor selector, Queue, Full Record Editor, Schedule |
| **Admin** | `admin@clinicflow.dev` | `Admin123!` | Analytics, QR Check-In Desk, Doctors & Specialties CRUD |

> **Portfolio / Recruiter Mode:** `Seed__EnableDemoData` and `Auth__EnableSharedDemoDoctorPortal` default to `true` so deployed instances immediately expose all 14 doctors, 8 specialties, and all 3 demo roles (**Patient**, **Shared Doctor Portal**, **Admin**). For a blank real-world clinical deployment, set `Seed__EnableDemoData=false`. Always configure a strong `Jwt__SigningKey` (>= 32 chars) and `Cors__AllowedOrigins` in production.

---

## Cloud & Multi-Mode Deployment Guide

ClinicFlow supports **every deployment topology** out of the box:

### 1. Unified Full-Stack Container (`Render`, `Railway`, `Fly.io`, `VPS`)
- Uses [Dockerfile](Dockerfile) (`Angular 22` SPA served by `.NET 10` on the same origin — zero CORS or cross-site cookie issues).
- Automatically binds dynamic cloud **`PORT`** env vars when `ASPNETCORE_URLS` is not set.
- Automatically parses standard cloud **`DATABASE_URL`** (`postgres://...`) and **`REDIS_URL`** (`redis://...` / `rediss://...`) URIs.

### 2. Separate Web + API Deployment (`Vercel / Netlify / Cloudflare Pages` + `Render / Railway`)
- `clinicflow.client/vercel.json` and `clinicflow.client/public/_redirects` handle SPA deep-link routing automatically.
- **Recommended (First-Party Cookies):** Proxy `/api/*` and `/uploads/*` from the static host to the backend API so cookies stay `SameSite=Lax`.
- **Direct Cross-Origin Mode:** Inject `window.__CF_CONFIG__ = { apiBaseUrl: "https://api.yourdomain.com" }` in `index.html`, set `Auth__CookieSameSite=None`, `Auth__RequireSecureCookies=true`, and add the frontend origin to `Cors__AllowedOrigins`.

### 3. Mobile & Flutter Web (`clinicflow_mobile`)
- **Android APK / Play Store AAB:**
  ```bash
  cd clinicflow_mobile
  flutter build appbundle --release --dart-define=CLINICFLOW_API_URL=https://api.yourdomain.com
  ```
  Place `android/key.properties` (excluded from Git) for production release signing; R8 minification & resource shrinking are pre-configured.
- **Flutter Web:**
  ```bash
  flutter build web --release --dart-define=CLINICFLOW_API_URL=https://api.yourdomain.com
  ```

### Environment Variables Reference

| Variable | Description |
| :--- | :--- |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `PORT` | Optional dynamic HTTP port (defaults to `8080` when `ASPNETCORE_URLS` is unset) |
| `ConnectionStrings__DefaultConnection` or `DATABASE_URL` | PostgreSQL ADO.NET string or `postgres://` URI (auto-normalized, bounded pool) |
| `ConnectionStrings__Redis` or `REDIS_URL` | Optional Redis connection string or `redis://` / `rediss://` URI (falls back to in-memory cache if omitted) |
| `Jwt__SigningKey` | Cryptographically random secret (>= 32 chars, must not contain `Dev_Signing_Key`) |
| `Cors__AllowedOrigins` (or `__0`) | Exact frontend origin(s), comma-separated or indexed |
| `Auth__RequireSecureCookies` | `true` behind HTTPS |
| `Auth__CookieSameSite` | `Lax` (default, same-origin/proxy) or `None` (direct cross-origin HTTPS) |
| `Seed__EnableDemoData` | `true` by default so all roles and demo accounts work out of the box (`false` for blank live clinic DB) |
| `Hangfire__Enabled` | `true` by default (`false` if targeting scale-to-zero serverless Postgres) |
| `Google__ClientId` | Optional Google OAuth Web Client ID |
| `Cloudinary__Url` | Recommended `cloudinary://key:secret@cloud_name` for persistent cloud media & authenticated private medical attachments |
