import 'dart:async';
import 'package:flutter/foundation.dart';
import 'package:google_sign_in/google_sign_in.dart';
import 'package:material_ui/material_ui.dart';
import '../core/app_state.dart';
import '../core/google_auth.dart';
import '../core/living_palette.dart';

class AuthScreen extends StatefulWidget {
  final ClinicAppState state;
  final VoidCallback onSuccess;

  const AuthScreen({super.key, required this.state, required this.onSuccess});

  @override
  State<AuthScreen> createState() => _AuthScreenState();
}

class _AuthScreenState extends State<AuthScreen> {
  bool _isLogin = true;
  bool _submitting = false;
  bool _googleLoading = false;
  bool _webGoogleReady = false;
  bool _webGoogleFailed = false;
  String? _error;

  final _nameCtrl = TextEditingController();
  final _emailCtrl = TextEditingController();
  final _passCtrl = TextEditingController();
  StreamSubscription<GoogleSignInAuthenticationEvent>? _googleSub;

  @override
  void initState() {
    super.initState();
    if (kIsWeb) {
      _initWebGoogleSignIn();
    }
  }

  Future<void> _initWebGoogleSignIn() async {
    if (!mounted) return;
    setState(() {
      _webGoogleFailed = false;
    });
    final clientId = widget.state.googleClientId ?? await widget.state.api.getGoogleClientId();
    if (!mounted) return;
    if (clientId == null || clientId.isEmpty) {
      setState(() {
        _webGoogleFailed = true;
        _error ??= widget.state.i18n.t('googleNotConfigured');
      });
      return;
    }
    try {
      await GoogleAuthService.ensureInitialized(clientId);
      if (!mounted) return;
      await _googleSub?.cancel();
      _googleSub = GoogleAuthService.authenticationEvents.listen(
        (event) async {
          if (event is GoogleSignInAuthenticationEventSignIn) {
            if (_googleLoading || _submitting) return;
            final idToken = event.user.authentication.idToken;
            if (idToken == null || idToken.isEmpty) {
              if (!mounted) return;
              setState(() => _error = widget.state.i18n.t('googleMissingToken'));
              return;
            }
            if (!mounted) return;
            setState(() {
              _googleLoading = true;
              _error = null;
            });
            try {
              await widget.state.loginWithGoogleToken(idToken);
              if (!mounted) return;
              widget.onSuccess();
            } catch (e) {
              if (!mounted) return;
              setState(() => _error = e.toString());
            } finally {
              if (mounted) setState(() => _googleLoading = false);
            }
          }
        },
        onError: (Object err) {
          if (!mounted) return;
          if (err is GoogleSignInException &&
              (err.code == GoogleSignInExceptionCode.canceled ||
               err.code == GoogleSignInExceptionCode.interrupted)) {
            setState(() => _googleLoading = false);
            return;
          }
          final msg = err is GoogleSignInException && (err.description?.isNotEmpty ?? false)
              ? err.description!
              : widget.state.i18n.t('googleSignInFailed');
          setState(() {
            _googleLoading = false;
            _error = msg;
          });
        },
      );
      if (mounted) {
        setState(() {
          _webGoogleReady = true;
          _webGoogleFailed = false;
        });
      }
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _webGoogleReady = false;
        _webGoogleFailed = true;
        _error = widget.state.i18n.t('googleLoadFailed');
      });
    }
  }

  @override
  void dispose() {
    _googleSub?.cancel();
    _nameCtrl.dispose();
    _emailCtrl.dispose();
    _passCtrl.dispose();
    super.dispose();
  }

  Future<void> _signInWithGoogle() async {
    if (kIsWeb || _googleLoading || _submitting) return;
    final t = widget.state.i18n;
    final clientId = widget.state.googleClientId ?? await widget.state.api.getGoogleClientId();
    if (!mounted) return;
    if (clientId == null || clientId.isEmpty) {
      setState(() => _error = t.t('googleNotConfigured'));
      return;
    }

    setState(() {
      _googleLoading = true;
      _error = null;
    });

    try {
      final idToken = await GoogleAuthService.signInAndGetIdToken(clientId);
      if (!mounted) return;
      if (idToken == null) {
        return; // Canceled by user
      }
      if (idToken.isEmpty) {
        setState(() => _error = t.t('googleMissingToken'));
        return;
      }
      await widget.state.loginWithGoogleToken(idToken);
      if (!mounted) return;
      widget.onSuccess();
    } catch (e) {
      if (!mounted) return;
      setState(() => _error = e.toString());
    } finally {
      if (mounted) setState(() => _googleLoading = false);
    }
  }

  Future<void> _submit() async {
    if (_submitting || _googleLoading) return;
    final email = _emailCtrl.text.trim();
    final pass = _passCtrl.text;
    if (email.isEmpty || pass.isEmpty) {
      setState(() => _error = widget.state.isArabic ? 'أدخل البريد وكلمة المرور.' : 'Enter email and password.');
      return;
    }
    if (!_isLogin) {
      if (_nameCtrl.text.trim().length < 2) {
        setState(() => _error = widget.state.isArabic ? 'أدخل الاسم الكامل (حرفان على الأقل).' : 'Enter full name (at least 2 characters).');
        return;
      }
      if (pass.length < 6) {
        setState(() => _error = widget.state.isArabic ? 'كلمة المرور يجب أن تكون 6 أحرف على الأقل.' : 'Password must be at least 6 characters.');
        return;
      }
    }
    setState(() {
      _submitting = true;
      _error = null;
    });

    try {
      if (_isLogin) {
        await widget.state.login(email, pass);
      } else {
        await widget.state.register(email, _nameCtrl.text.trim(), pass);
      }
      if (!mounted) return;
      widget.onSuccess();
    } catch (e) {
      if (!mounted) return;
      setState(() => _error = e.toString());
    } finally {
      if (mounted) setState(() => _submitting = false);
    }
  }

  void _fillDemo(String email, String pass) {
    setState(() {
      _isLogin = true;
      _emailCtrl.text = email;
      _passCtrl.text = pass;
      _error = null;
    });
  }

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    final t = widget.state.i18n;

    return ListView(
      padding: const EdgeInsets.fromLTRB(16, 12, 16, 100),
      children: [
        BentoGlassCard(
          highlightBorder: true,
          padding: const EdgeInsets.all(20),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text(
                'ClinicFlow',
                style: TextStyle(color: c.c1, fontSize: 13, fontWeight: FontWeight.w700),
              ),
              const SizedBox(height: 4),
              Text(
                _isLogin ? t.t('signIn') : t.t('createAccount'),
                style: TextStyle(color: c.tMain, fontSize: 22, fontWeight: FontWeight.w800),
              ),
              const SizedBox(height: 16),
              Row(
                children: [
                  Expanded(
                    child: _ModeTab(
                      label: t.t('signIn'),
                      active: _isLogin,
                      onTap: () => setState(() => _isLogin = true),
                    ),
                  ),
                  const SizedBox(width: 8),
                  Expanded(
                    child: _ModeTab(
                      label: t.t('createAccount'),
                      active: !_isLogin,
                      onTap: () => setState(() => _isLogin = false),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 16),
              if (!_isLogin) ...[
                _InputField(
                  controller: _nameCtrl,
                  label: t.t('fullName'),
                  hint: 'Omar Khaled',
                ),
                const SizedBox(height: 12),
              ],
              _InputField(
                controller: _emailCtrl,
                label: t.t('email'),
                hint: 'patient@clinicflow.dev',
                keyboardType: TextInputType.emailAddress,
              ),
              const SizedBox(height: 12),
              _InputField(
                controller: _passCtrl,
                label: t.t('password'),
                hint: '••••••••',
                obscureText: true,
              ),
              if (_error != null) ...[
                const SizedBox(height: 12),
                Container(
                  padding: const EdgeInsets.all(12),
                  decoration: BoxDecoration(
                    color: const Color(0x26EF4444),
                    borderRadius: BorderRadius.circular(12),
                    border: Border.all(color: const Color(0x66EF4444)),
                  ),
                  child: Text(_error!, style: const TextStyle(color: Color(0xFFFCA5A5), fontSize: 13)),
                ),
              ],
              const SizedBox(height: 16),
              GlowButton(
                label: _isLogin ? t.t('signIn') : t.t('createAccount'),
                loading: _submitting,
                onPressed: _submit,
              ),
              const SizedBox(height: 14),
              Row(
                children: [
                  Expanded(child: Divider(color: Colors.white.withValues(alpha: 0.12))),
                  Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 10),
                    child: Text(t.t('orDivider'), style: TextStyle(color: c.tSubtle, fontSize: 11, fontWeight: FontWeight.w700)),
                  ),
                  Expanded(child: Divider(color: Colors.white.withValues(alpha: 0.12))),
                ],
              ),
              const SizedBox(height: 14),
              if (kIsWeb && _webGoogleReady)
                _googleLoading
                    ? SizedBox(
                        height: 44,
                        child: Center(
                          child: SizedBox(
                            width: 22,
                            height: 22,
                            child: CircularProgressIndicator(strokeWidth: 2, color: c.c1),
                          ),
                        ),
                      )
                    : GoogleAuthService.buildWebButton(isArabic: widget.state.isArabic)
              else if (kIsWeb && _webGoogleFailed)
                SizedBox(
                  height: 44,
                  child: Center(
                    child: OutlinedButton.icon(
                      onPressed: _initWebGoogleSignIn,
                      icon: const Icon(Icons.refresh_rounded, size: 18),
                      label: Text(t.t('retry')),
                    ),
                  ),
                )
              else if (kIsWeb)
                SizedBox(
                  height: 44,
                  child: Center(
                    child: SizedBox(
                      width: 20,
                      height: 20,
                      child: CircularProgressIndicator(strokeWidth: 2, color: c.c1),
                    ),
                  ),
                )
              else if (!kIsWeb)
                OutlinedButton(
                  onPressed: (_submitting || _googleLoading) ? null : _signInWithGoogle,
                  style: OutlinedButton.styleFrom(
                    padding: const EdgeInsets.symmetric(vertical: 13, horizontal: 16),
                    foregroundColor: c.tMain,
                    backgroundColor: Colors.white.withValues(alpha: 0.06),
                    side: BorderSide(color: c.c1.withValues(alpha: 0.38)),
                    shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
                  ),
                  child: _googleLoading
                      ? SizedBox(
                          width: 20,
                          height: 20,
                          child: CircularProgressIndicator(strokeWidth: 2, color: c.c1),
                        )
                      : Row(
                          mainAxisAlignment: MainAxisAlignment.center,
                          children: [
                            Container(
                              width: 22,
                              height: 22,
                              alignment: Alignment.center,
                              decoration: BoxDecoration(
                                color: Colors.white,
                                borderRadius: BorderRadius.circular(999),
                              ),
                              child: const Text(
                                'G',
                                style: TextStyle(
                                  color: Color(0xFF0F172A),
                                  fontWeight: FontWeight.w900,
                                  fontSize: 13,
                                ),
                              ),
                            ),
                            const SizedBox(width: 10),
                            Flexible(
                              child: Text(
                                t.t('continueWithGoogle'),
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: TextStyle(color: c.tMain, fontWeight: FontWeight.w700, fontSize: 14),
                              ),
                            ),
                          ],
                        ),
                ),
              if (const bool.fromEnvironment('CLINICFLOW_SHOW_DEMO', defaultValue: true)) ...[
                const SizedBox(height: 18),
                Divider(color: Colors.white.withValues(alpha: 0.1)),
                const SizedBox(height: 10),
                Text(
                  t.t('demoAccounts'),
                  style: TextStyle(color: c.cw, fontSize: 12, fontWeight: FontWeight.w700),
                ),
                const SizedBox(height: 8),
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: [
                    OutlinedButton(
                      onPressed: () => _fillDemo('patient@clinicflow.dev', 'Patient123!'),
                      style: OutlinedButton.styleFrom(
                        foregroundColor: c.tMain,
                        side: BorderSide(color: c.c1.withValues(alpha: 0.35)),
                        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
                      ),
                      child: Text(t.t('demoPatient')),
                    ),
                    OutlinedButton(
                      onPressed: () => _fillDemo('sara.patient@clinicflow.dev', 'Patient123!'),
                      style: OutlinedButton.styleFrom(
                        foregroundColor: c.tMain,
                        side: BorderSide(color: c.c1.withValues(alpha: 0.35)),
                        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
                      ),
                      child: Text(t.t('demoSara')),
                    ),
                  ],
                ),
              ],
            ],
          ),
        ),
      ],
    );
  }
}

class _ModeTab extends StatelessWidget {
  final String label;
  final bool active;
  final VoidCallback onTap;

  const _ModeTab({required this.label, required this.active, required this.onTap});

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    return GestureDetector(
      onTap: onTap,
      child: Container(
        padding: const EdgeInsets.symmetric(vertical: 10),
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(12),
          gradient: active ? LinearGradient(colors: [c.c1, c.c2]) : null,
          color: active ? null : Colors.white.withValues(alpha: 0.05),
        ),
        child: Text(
          label,
          textAlign: TextAlign.center,
          style: TextStyle(
            color: active ? const Color(0xFF051113) : c.tMuted,
            fontWeight: FontWeight.w700,
            fontSize: 13,
          ),
        ),
      ),
    );
  }
}

class _InputField extends StatelessWidget {
  final TextEditingController controller;
  final String label;
  final String hint;
  final bool obscureText;
  final TextInputType? keyboardType;

  const _InputField({
    required this.controller,
    required this.label,
    required this.hint,
    this.obscureText = false,
    this.keyboardType,
  });

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(label, style: TextStyle(color: c.tMuted, fontSize: 12, fontWeight: FontWeight.w600)),
        const SizedBox(height: 6),
        TextField(
          controller: controller,
          obscureText: obscureText,
          keyboardType: keyboardType,
          style: TextStyle(color: c.tMain, fontSize: 14),
          decoration: InputDecoration(
            hintText: hint,
            hintStyle: TextStyle(color: c.tSubtle),
            filled: true,
            fillColor: Colors.black.withValues(alpha: 0.32),
            contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
            enabledBorder: OutlineInputBorder(
              borderRadius: BorderRadius.circular(14),
              borderSide: BorderSide(color: c.c1.withValues(alpha: 0.22)),
            ),
            focusedBorder: OutlineInputBorder(
              borderRadius: BorderRadius.circular(14),
              borderSide: BorderSide(color: c.c1, width: 1.4),
            ),
          ),
        ),
      ],
    );
  }
}
