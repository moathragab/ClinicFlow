import 'package:material_ui/material_ui.dart';
import 'core/app_state.dart';
import 'core/living_palette.dart';
import 'core/models.dart';
import 'screens/auth_screen.dart';
import 'screens/book_slot_screen.dart';
import 'screens/home_screen.dart';
import 'screens/vault_screen.dart';
import 'screens/visits_screen.dart';

void main() {
  runApp(const ClinicFlowMobileApp());
}

class ClinicFlowMobileApp extends StatefulWidget {
  final ClinicAppState? appState;
  const ClinicFlowMobileApp({super.key, this.appState});

  @override
  State<ClinicFlowMobileApp> createState() => _ClinicFlowMobileAppState();
}

class _ClinicFlowMobileAppState extends State<ClinicFlowMobileApp> with SingleTickerProviderStateMixin {
  late final LivingPaletteController _palette;
  late final ClinicAppState _state;

  @override
  void initState() {
    super.initState();
    _palette = LivingPaletteController(this);
    _state = widget.appState ?? ClinicAppState();
    if (widget.appState == null) {
      _state.bootstrap();
    }
  }

  @override
  void dispose() {
    _palette.dispose();
    if (widget.appState == null) {
      _state.dispose();
    }
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return LivingPaletteScope(
      controller: _palette,
      child: ListenableBuilder(
        listenable: _state,
        builder: (context, _) {
          final primaryFont = _state.isArabic ? 'IBMPlexSansArabic' : 'PlusJakartaSans';
          final baseTheme = ThemeData.dark(useMaterial3: true);
          return MaterialApp(
            debugShowCheckedModeBanner: false,
            title: 'ClinicFlow Mobile',
            theme: baseTheme.copyWith(
              textTheme: baseTheme.textTheme.apply(
                fontFamily: primaryFont,
                fontFamilyFallback: const ['Cairo', 'Outfit', 'PlusJakartaSans', 'IBMPlexSansArabic'],
              ),
            ),
            builder: (context, child) {
              return Directionality(
                textDirection: _state.isArabic ? TextDirection.rtl : TextDirection.ltr,
                child: TouchGlassOverlay(
                  child: child ?? const SizedBox.shrink(),
                ),
              );
            },
            home: _ClinicFlowShell(state: _state),
          );
        },
      ),
    );
  }
}

class _ClinicFlowShell extends StatefulWidget {
  final ClinicAppState state;
  const _ClinicFlowShell({required this.state});

  @override
  State<_ClinicFlowShell> createState() => _ClinicFlowShellState();
}

class _ClinicFlowShellState extends State<_ClinicFlowShell> {
  int _tab = 0; // 0: Home, 1: Book, 2: Visits, 3: Vault, 4: Auth
  DoctorItem? _preselectedDoctor;

  void _navigate(int index, {DoctorItem? doctor}) {
    setState(() {
      _preselectedDoctor = doctor;
      _tab = index;
    });
  }

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    final t = widget.state.i18n;

    final body = switch (_tab) {
      0 => HomeScreen(state: widget.state, onNavigate: _navigate),
      1 => BookSlotScreen(
          state: widget.state,
          initialDoctor: _preselectedDoctor,
          onRequireAuth: () => _navigate(4),
        ),
      2 => VisitsScreen(state: widget.state, onRequireAuth: () => _navigate(4)),
      3 => VaultScreen(state: widget.state, onRequireAuth: () => _navigate(4)),
      _ => AuthScreen(state: widget.state, onSuccess: () => _navigate(0)),
    };

    return Scaffold(
      backgroundColor: Colors.transparent,
      body: LivingBackground(
        child: SafeArea(
          child: Center(
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 620),
              child: Stack(
                children: [
                  Column(
                    children: [
                      // Clean Header: Logo + Language Toggle + Auth Only (No Theme Switchers)
                      Padding(
                        padding: const EdgeInsets.fromLTRB(16, 10, 16, 4),
                        child: BentoGlassCard(
                          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
                          child: Row(
                            children: [
                              Container(
                                width: 34,
                                height: 34,
                                decoration: BoxDecoration(
                                  borderRadius: BorderRadius.circular(10),
                                  gradient: LinearGradient(colors: [c.c1, c.c2, c.cw]),
                                ),
                                alignment: Alignment.center,
                                child: const Text(
                                  'C+',
                                  style: TextStyle(color: Color(0xFF051113), fontWeight: FontWeight.w900, fontSize: 13),
                                ),
                              ),
                              const SizedBox(width: 10),
                              Expanded(
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    Text(
                                      'ClinicFlow',
                                      maxLines: 1,
                                      overflow: TextOverflow.ellipsis,
                                      style: TextStyle(color: c.tMain, fontWeight: FontWeight.w800, fontSize: 15),
                                    ),
                                    Text(
                                      t.t('brandSub'),
                                      maxLines: 1,
                                      overflow: TextOverflow.ellipsis,
                                      style: TextStyle(color: c.tMuted, fontSize: 11),
                                    ),
                                  ],
                                ),
                              ),
                              TextButton(
                                onPressed: widget.state.toggleLanguage,
                                child: Text(widget.state.isArabic ? 'EN' : 'العربية', style: TextStyle(color: c.tMain, fontWeight: FontWeight.w700)),
                              ),
                              const SizedBox(width: 4),
                              if (widget.state.user == null)
                                GestureDetector(
                                  onTap: () => _navigate(4),
                                  child: Container(
                                    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 7),
                                    decoration: BoxDecoration(
                                      borderRadius: BorderRadius.circular(12),
                                      gradient: LinearGradient(colors: [c.c1, c.c2, c.cw]),
                                    ),
                                    child: Text(
                                      t.t('signIn'),
                                      style: const TextStyle(color: Color(0xFF051113), fontWeight: FontWeight.w800, fontSize: 12),
                                    ),
                                  ),
                                )
                              else
                                TextButton(
                                  onPressed: widget.state.logout,
                                  child: Text(t.t('signOut'), style: TextStyle(color: c.cw, fontWeight: FontWeight.w700, fontSize: 12)),
                                ),
                            ],
                          ),
                        ),
                      ),
                      Expanded(child: body),
                    ],
                  ),
                  // Floating Bottom Pill Dock (hidden when soft keyboard is open)
                  if (MediaQuery.viewInsetsOf(context).bottom == 0)
                    Positioned(
                      left: 12,
                      right: 12,
                      bottom: 12,
                      child: BentoGlassCard(
                        padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 6),
                        child: Row(
                          children: [
                            Expanded(child: _DockBtn(icon: Icons.home_rounded, label: t.t('navHome'), active: _tab == 0, onTap: () => _navigate(0))),
                            Expanded(child: _DockBtn(icon: Icons.calendar_month_rounded, label: t.t('navBook'), active: _tab == 1, onTap: () => _navigate(1))),
                            Expanded(child: _DockBtn(icon: Icons.qr_code_2_rounded, label: t.t('navVisits'), active: _tab == 2, onTap: () => _navigate(2))),
                            Expanded(child: _DockBtn(icon: Icons.folder_shared_rounded, label: t.t('navVault'), active: _tab == 3, onTap: () => _navigate(3))),
                          ],
                        ),
                      ),
                    ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _DockBtn extends StatelessWidget {
  final IconData icon;
  final String label;
  final bool active;
  final VoidCallback onTap;

  const _DockBtn({required this.icon, required this.label, required this.active, required this.onTap});

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    return GestureDetector(
      behavior: HitTestBehavior.opaque,
      onTap: onTap,
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 4, vertical: 7),
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(999),
          gradient: active ? LinearGradient(colors: [c.c1, c.c2, c.cw]) : null,
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(icon, size: 20, color: active ? const Color(0xFF051113) : c.tMuted),
            const SizedBox(height: 2),
            Text(
              label,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              textAlign: TextAlign.center,
              style: TextStyle(
                color: active ? const Color(0xFF051113) : c.tMuted,
                fontSize: 11,
                fontWeight: FontWeight.w700,
              ),
            ),
          ],
        ),
      ),
    );
  }
}
