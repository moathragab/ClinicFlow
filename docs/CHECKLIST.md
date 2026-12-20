# ClinicFlow — Quality, Security & Implementation Checklist

This checklist ensures every stage of **ClinicFlow** (`Server`, `Angular Web`, `Flutter Mobile`, `DevOps`) meets production and portfolio standards without missing security, validation, or testing requirements.

---

## Phase 1 & 2 — `.NET 10` Backend (`ClinicFlow.Server` + `ClinicFlow.Tests`)
- [x] **Docker Infrastructure:** Isolated `PostgreSQL 17` (`5433`) & `Redis 7` (`6380`) via `docker-compose.yml` + `.env` excluded from Git.
- [x] **EF Core Migrations:** `InitialCreate` migration + `await db.Database.MigrateAsync()` on startup (no `EnsureCreatedAsync`).
- [x] **Dual Auth:** `HttpOnly` + `Secure` + `SameSite` cookies for Web, `Bearer JWT` + `Refresh Token Rotation` for Mobile, plus Google OAuth support.
- [x] **Concurrency & Domain Integrity:** `SlotEngine` + filtered unique index preventing double-booking (`409 Conflict`).
- [x] **Security Hardening:** `FluentValidation` + `ValidationFilter<T>`, `Rate Limiting` on auth endpoints (`30 req/min`), `Security Headers` (`nosniff`, `DENY`, `Referrer-Policy`, `Permissions-Policy`), production `CORS` & `Jwt:SigningKey` guard, `IDOR` protection + audit logging on `MedicalRecords`.
- [x] **Background Jobs & Cloud Storage:** `Transactional Outbox` + `Hangfire` on PostgreSQL, `Cloudinary` upload service with safe local fallback.
- [x] **Real-Time SignalR (`/hubs/clinic`):** Role-isolated `ClinicHub` + `ClinicRealtimeNotifier` broadcasting live pulse, slot, queue, QR check-in, medical record, and outbox notification updates over WebSockets.
- [x] **Build & Tests:** `0 Warning(s), 0 Error(s)` and `ClinicFlow.Tests` (`7 / 7 passed`).
- [x] **Performance & Cloud Hardening:** Brotli/Gzip HTTPS compression, composite DB indexes (`AddQueueCheckInAndOutboxIndexes`), `DATABASE_URL`/`REDIS_URL`/`PORT` cloud normalization, authenticated private Cloudinary attachments + remote deletion, configurable `Auth:CookieSameSite`, daily expired-token/outbox cleanup job, and bounded app/Hangfire pools.

---

## Phase 3 — `Angular 22` Web App (`clinicflow.client`)
- [x] **Design System Fidelity (`DESIGN_SYSTEM.md`):**
  - `Living Linear-Gradient` 30s loop (`Aurora Sage` → `Velvet Ocean` → `Warm Espresso`) using `@property <color>` for backgrounds, accents, text (`--t-main`, `--t-muted`, `--t-subtle`), and smoked glass (`--glass-tint`).
  - **Zero** manual theme/mood buttons in header (Logo + `EN / العربية` + Auth/User only).
  - Cursor-tracking `.bento` spotlight (driven outside Angular Zone via `requestAnimationFrame`), 3 aurora orbs, subtle film grain, floating bokeh, smooth ECG wave, capacity ring, `.glow-btn`, `.holo-pass` QR, and unified sticky **Top Navigation Bar** (`cf-topbar` / `cf-topnav`).
- [x] **Performance & Separate-Origin Ready:** All 8 routes lazy-loaded (`loadComponent`), memoized `computed()` glass controls, `API_BASE_URL` / `resolveAssetUrl`, `vercel.json` & `public/_redirects`, WCAG AA contrast & `:focus-visible` accessibility.
- [x] **Bilingual `EN / AR` (`LTR / RTL`):** Instant toggle updating `document.documentElement.dir` & `lang`, persisted in `localStorage`, complete translations across all 8 views.
- [x] **Auth, Security & Guards:**
  - `AuthInterceptor` sending `withCredentials: true` and auto-refreshing via `POST /api/auth/refresh` on `401` (with single-flight / loop protection).
  - `authGuard` & `roleGuard` protecting `/doctor/**` (`Doctor`, `Admin`) and `/admin/**` (`Admin`).
  - Demo account quick-fill buttons (`Patient`, `Doctor`, `Admin`) enabled on `/auth` for live portfolio/recruiter role preview.
- [x] **All 8 Web Screens & UX States:**
  - Patient: `01 Home & Booking`, `02 Doctors Directory`, `03 Appointments & Medical Vault`, `04 Sign In & Register`.
  - Doctor: `05 Queue & Consultation` (vitals, diagnosis, prescriptions, Cloudinary attachment upload), `06 Weekly Schedule`.
  - Admin: `07 Analytics & QR Check-In`, `08 Manage Doctors & Specialties` (create specialty, create doctor, toggle active, upload avatar).
  - Proper **Loading**, **Empty**, and **Error** states + toast notifications on every view.
- [x] **Real-Time SignalR Sync:** `RealtimeService` (`@microsoft/signalr`) + `/hubs` WebSocket proxy with automatic SWR cache invalidation and role-aware reconnection across Patient, Doctor, and Admin views.
- [x] **Verification:** `ng test` (Vitest) passing and `ng build` (`production`) succeeding with `0` errors.

---

## Phase 4 — `Flutter` Mobile & Web App (`clinicflow_mobile`)
- [x] **Design System Fidelity:** Root `AnimationController` (30s) + `TweenSequence<Color?>` matching `DESIGN_SYSTEM.md`, `BackdropFilter`, `MouseRegion` spotlight on Web.
- [x] **Platform & Security:** `kIsWeb` handling (`withCredentials` / `CORS` on Web, `flutter_secure_storage` for `Bearer` + `Refresh` tokens on Android), `shared_preferences` for language/preferences.
- [x] **All 5 Screens:** Auth, Home, Book Slot, My Visits & QR Pass (with detail Bottom Sheet), Medical Vault (records, prescriptions, attachment viewer).
- [x] **Verification:** `flutter analyze` (`No issues found`), `flutter test` passing, R8 + `key.properties` Android release signing config, `allowBackup="false"`, dark splash screen, throttled `LivingPaletteController`, and safe origin-scoped attachment auth headers.

---

## Phase 5 — DevOps, CI/CD & Documentation
- [x] **Containerization:** Production multi-stage `Dockerfile` + `.dockerignore` + `docker-compose.prod.yml` for `ClinicFlow.Server` + `clinicflow.client` (non-root `app` user + healthcheck).
- [x] **CI Pipeline:** `.github/workflows/ci.yml` for `.NET 10` (`Postgres 17` + `Redis 7`), `Angular 22`, `Flutter`, and `Docker` image verification.
- [x] **Documentation:** Root `README.md` with Mermaid architecture diagram, security overview, setup steps, cloud deployment checklist, and demo accounts.
- [x] **Git Hygiene:** `.env`, `App_Data/`, `wwwroot/uploads/`, and secrets excluded in `.gitignore` and `.dockerignore`.
