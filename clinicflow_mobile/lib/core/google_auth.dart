import 'dart:async';
import 'package:flutter/foundation.dart';
import 'package:google_sign_in/google_sign_in.dart';
import 'package:material_ui/material_ui.dart';
import 'google_auth_web_stub.dart'
    if (dart.library.js_interop) 'google_auth_web_impl.dart' as web_gis;

class GoogleAuthService {
  static String? _initializedKey;
  static Future<void>? _initFuture;

  static Future<void> ensureInitialized(String webClientId) async {
    final key = '${kIsWeb ? 'web' : 'mobile'}:$webClientId';
    if (_initializedKey == key) return;
    if (kIsWeb && _initializedKey != null) return;
    if (_initFuture != null) {
      await _initFuture;
      if (_initializedKey == key || (kIsWeb && _initializedKey != null)) return;
    }

    _initFuture = () async {
      await GoogleSignIn.instance.initialize(
        clientId: kIsWeb ? webClientId : null,
        serverClientId: kIsWeb ? null : webClientId,
      );
      _initializedKey = key;
    }();

    try {
      await _initFuture;
    } finally {
      _initFuture = null;
    }
  }

  static bool get supportsInteractiveButton => !kIsWeb && GoogleSignIn.instance.supportsAuthenticate();

  static Stream<GoogleSignInAuthenticationEvent> get authenticationEvents =>
      GoogleSignIn.instance.authenticationEvents;

  static Future<String?> signInAndGetIdToken(String webClientId) async {
    await ensureInitialized(webClientId);
    try {
      final account = await GoogleSignIn.instance.authenticate();
      return account.authentication.idToken;
    } on GoogleSignInException catch (e) {
      if (e.code == GoogleSignInExceptionCode.canceled ||
          e.code == GoogleSignInExceptionCode.interrupted) {
        return null;
      }
      rethrow;
    }
  }

  static Widget buildWebButton({bool isArabic = false}) =>
      web_gis.buildGoogleWebSignInButton(isArabic: isArabic);

  static Future<void> signOutQuietly() async {
    if (_initializedKey == null) return;
    try {
      await GoogleSignIn.instance.signOut();
    } catch (_) {}
  }
}
