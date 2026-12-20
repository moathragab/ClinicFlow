# ClinicFlow — Official Design System Specification ("Living Linear-Gradient")

> **Status:** Approved & Locked  
> **Visual Reference:** [`clinicflow-living-reference.html`](./clinicflow-living-reference.html)  
> **Full 13-Screen Blueprint:** [`clinicflow-full-blueprint.html`](./clinicflow-full-blueprint.html)  
> **Rule:** Every web (`Angular`), mobile (`Flutter`), and `Figma` screen MUST follow this specification faithfully.

---

## 1. Core Philosophy & Rules
1. **Zero White Background:** Always use the deep velvet obsidian-tinted gradient canvas for eye comfort.
2. **Zero Manual Theme/Mood Buttons:** There are **NO** color-picker dots or manual theme toggles in the header. The header contains only the **ClinicFlow logo** and the **language toggle (`EN` / `العربية`)** (plus auth/profile action when logged in).
3. **One Seamless Living Gradient:** Instead of sudden switches, the entire UI (background, aurora ribbons, bokeh particles, card borders, spotlight, gradient headline, ECG wave, capacity ring, primary CTA button, active dock pill, and holographic QR pass) continuously and smoothly morphs through **3 color moods** over a **30-second** `ease-in-out` infinite loop.
4. **Bilingual First:** Default is **English (`LTR`)** with a 1-click toggle to **Arabic (`RTL`)**.

---

## 2. The 3-Phase Living Color Cycle (`30s ease-in-out infinite`)

| Phase | Mood Name | `--bg-1` (Start) | `--bg-2` (Mid) | `--bg-3` (End) | `--c-1` (Primary) | `--c-2` (Secondary) | `--c-w` (Warm Accent) | `--t-main` | `--t-muted` | `--t-subtle` | `--glass-tint` |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **`0%` / `100%`** | **Aurora Sage** | `#061311` | `#0D2621` | `#08181A` | `#2DD4BF` | `#34D399` | `#FCD34D` | `#EFF7F4` | `#9CC0B6` | `#678B81` | `#091B17` |
| **`33.3%`** | **Velvet Ocean** | `#060F1E` | `#0C213D` | `#0A172B` | `#38BDF8` | `#818CF8` | `#FDBA74` | `#EFF5FC` | `#9CB6D4` | `#6682A3` | `#091628` |
| **`66.6%`** | **Warm Espresso** | `#14100E` | `#241B16` | `#181312` | `#E6B88A` | `#6EE7B7` | `#F4A261` | `#FAF3EC` | `#CBB7A6` | `#948070` | `#1F1814` |

### Dynamic Text & Glass Tokens (Synced via `@property <color>`)
- Never hardcode cold gray text (`#A0B6B8`) or fixed glass (`rgba(11,20,24,0.58)`).
- Always animate `--t-main`, `--t-muted`, `--t-subtle`, and `--glass-tint` inside the same 30s `livingPalette` loop so typography and glass surfaces warm up in Espresso and cool down in Ocean harmoniously.
- **Dark Text on Gradient Buttons:** `#051113`
- **Bento Smoked Glass:** `color-mix(in srgb, var(--glass-tint) 68%, transparent)` with `backdrop-filter: blur(24px)`

---

## 3. Motion, Gradients & Effects (Web / Angular Exact Specs)
- **CSS `@property` Registration:** Register `--bg-1`, `--bg-2`, `--bg-3`, `--c-1`, `--c-2`, `--c-w` as `syntax: '<color>'` and `--grad-pos` as `syntax: '<percentage>'` (`inherits: true`) so browsers interpolate every `linear-gradient` smoothly at 60fps.
- **Background:** `linear-gradient(135deg, var(--bg-1) 0%, var(--bg-2) 48%, var(--bg-3) 100%)` with `background-size: 200% 200%`, `background-position: var(--grad-pos) 50%` (`glidePos` `18s ease-in-out infinite`).
- **Aurora Orbs (`3`):** `filter: blur(95px)`, `mix-blend-mode: screen`, `opacity: 0.28`, `linear-gradient` fills tied to `--c-1`, `--c-2`, `--c-w`, drifting slowly (`20s`, `24s`, `22s` `ease-in-out infinite alternate`).
- **Anti-Banding Film Grain:** Inline SVG `feTurbulence` overlay, `opacity: 0.025`, `pointer-events: none`.
- **Floating Bokeh Particles:** `14` small circles drifting upward (`16s–36s` linear infinite), peak `opacity: 0.14`, filled with `linear-gradient(135deg, var(--c-1), var(--c-w))`.
- **Cursor-Tracking Spotlight:** On `.bento` `pointermove`, update `--mx` and `--my` to render a `380px` radial glow mixing `--c-1` (`16%`) and `--c-2` (`8%`) fading to `transparent` (`72%`).
- **Specular Glass Border & Shadow:**
  - Border: `1px solid color-mix(in srgb, var(--c-1) 18%, rgba(255,255,255,0.08))` (hover: `42%`).
  - Shadow: `inset 0 1px 0 rgba(255,255,255,0.10), 0 18px 44px -20px rgba(0,0,0,0.72)`.
- **Hero Card Border:** Static diagonal gradient border (`--c-1` → `rgba(255,255,255,0.10)` → `--c-2` → `--c-w`) — no dizzy spinning border.
- **Primary CTA Button (`.glow-btn`):** `linear-gradient(120deg, var(--c-1) 0%, var(--c-2) 55%, var(--c-w) 100%)` with hover-only skewed white sheen sweep (`0.65s`).
- **Animated ECG Line:** `stroke-dasharray: 420`, `4s cubic-bezier(0.4,0,0.2,1) infinite`, `linearGradient` (`--c-1` → `--c-2` → `--c-w`).
- **Holographic QR Pass (`.holo-pass`):** Diagonal tinted glass with `4.8s` gentle white sheen sweep.

---

## 4. Flutter Translation (Android + Flutter Web)
- Drive the same 30-second cycle using a single root `AnimationController(duration: Duration(seconds: 30))..repeat()` exposed via an `InheritedNotifier` / `Provider` (`LivingPalette`).
- Interpolate all 6 colors with `TweenSequence<Color?>` (`weight: 33.3` each) returning the exact same hex stops.
- Use `BackdropFilter(filter: ImageFilter.blur(sigmaX: 24, sigmaY: 24))` inside `ClipRRect` for Bento glass cards (keep card count sensible for 60fps on Android).
- Wrap interactive cards with `MouseRegion(onHover: ...)` on Web/Desktop to replicate the exact cursor-tracking spotlight.
- Respect `kIsWeb` for browser compatibility (`shared_preferences`, `CORS`, responsive width constraint).

---

## 5. Typography & Radii
- **English (`LTR`):** Headings `Plus Jakarta Sans` (`600`/`700`/`800`), Body & UI `Inter` (`tabular-nums` for times/prices/counts).
- **Arabic (`RTL`):** `Cairo` or `Tajawal`.
- **Border Radii:** Bento Card `26px`, Header `22px`, Inner Tile/Button `16px`, Chips/Slots `12px–9999px`, Floating Dock `9999px`.

---

## 6. Core Navigation & Views
Floating bottom pill dock (or responsive nav shell):
1. **Patient Portal:** Hero + ECG wave, Capacity Ring, Specialist Discovery + filter chips, Instant Slot Reserve + Holographic QR Pass.
2. **Doctor Console:** Live Patient Queue (interactive status progression), Weekly Appointments chart.
3. **Mobile App (`Flutter`):** Patient greeting, Next Visit QR Pass, Quick Actions, full booking & records flow.
4. **Medical Vault:** Cloud-uploaded lab reports (`PDF` / `Cloudinary`) & Digital Prescriptions (strict patient-only `IDOR` protection).
