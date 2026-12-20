import 'dart:async';
import 'dart:convert';
import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;
import 'models.dart';
import 'token_storage.dart';

class ApiException implements Exception {
  final int statusCode;
  final String message;
  const ApiException(this.statusCode, this.message);

  @override
  String toString() => message;
}

class ClinicApiClient {
  static const Duration _requestTimeout = Duration(seconds: 12);
  static const Set<String> _noRefreshPaths = {
    '/api/auth/login',
    '/api/auth/register',
    '/api/auth/google',
    '/api/auth/refresh',
    '/api/auth/logout',
  };

  static String defaultBaseUrl() {
    const defined = String.fromEnvironment('CLINICFLOW_API_URL');
    if (defined.isNotEmpty) return defined;
    if (kIsWeb) {
      if (kDebugMode) {
        return Uri.base.scheme == 'https' ? 'https://localhost:7037' : 'http://localhost:5013';
      }
      return Uri.base.origin;
    }
    return 'http://10.0.2.2:5013';
  }

  String baseUrl;
  final bool _autoDetectHost;
  final bool _ownsHttpClient;
  bool _hostResolved = false;
  Future<void>? _hostResolutionInFlight;
  final http.Client _http;
  final TokenStorage _tokens;
  Future<bool>? _refreshInFlight;
  VoidCallback? onSessionExpired;

  ClinicApiClient({
    String? baseUrl,
    http.Client? httpClient,
    TokenStorage? tokenStorage,
    this.onSessionExpired,
  })  : baseUrl = (baseUrl ?? defaultBaseUrl()).replaceAll(RegExp(r'/$'), ''),
        _autoDetectHost =
            kDebugMode &&
            baseUrl == null &&
            httpClient == null &&
            const String.fromEnvironment('CLINICFLOW_API_URL').isEmpty,
        _ownsHttpClient = httpClient == null,
        _http = httpClient ?? http.Client(),
        _tokens = tokenStorage ?? PlatformTokenStorage();

  bool get supportsRealtime => _ownsHttpClient;

  void dispose() {
    if (_ownsHttpClient) {
      _http.close();
    }
  }

  Future<Uri?> buildSignalRWebSocketUri() async {
    await _ensureDebugHostResolved();
    final token = await _tokens.readAccessToken();
    final headers = <String, String>{
      'X-Client-Type': 'mobile',
      if (token != null && token.isNotEmpty) 'Authorization': 'Bearer $token',
    };
    final negotiateUri = Uri.parse('$baseUrl/hubs/clinic/negotiate?negotiateVersion=1');
    String? connectionToken;
    try {
      final res = await _http.post(negotiateUri, headers: headers).timeout(const Duration(seconds: 5));
      if (res.statusCode >= 200 && res.statusCode < 300) {
        final decoded = jsonDecode(res.body);
        if (decoded is Map<String, dynamic>) {
          connectionToken = decoded['connectionToken']?.toString() ?? decoded['connectionId']?.toString();
        }
      }
    } catch (_) {
      return null;
    }

    final parsed = Uri.tryParse(baseUrl);
    if (parsed == null) return null;
    final wsScheme = parsed.scheme == 'https' ? 'wss' : 'ws';
    final query = <String, String>{};
    if (connectionToken != null && connectionToken.isNotEmpty) {
      query['id'] = connectionToken;
    }
    if (token != null && token.isNotEmpty) {
      query['access_token'] = token;
    }
    return parsed.replace(
      scheme: wsScheme,
      path: '${parsed.path.replaceAll(RegExp(r'/$'), '')}/hubs/clinic',
      queryParameters: query.isEmpty ? null : query,
    );
  }

  bool isSameOrigin(String url) {
    final target = Uri.tryParse(url);
    final api = Uri.tryParse(baseUrl);
    if (target == null || api == null) return false;
    if (!target.hasScheme) return true;
    return target.scheme == api.scheme && target.host == api.host && target.port == api.port;
  }

  Future<Map<String, String>> authHeaders() async {
    final token = await _tokens.readAccessToken();
    if (token == null || token.isEmpty) return const {};
    return {'Authorization': 'Bearer $token'};
  }

  void setCustomBaseUrl(String url) {
    final trimmed = url.trim().replaceAll(RegExp(r'/$'), '');
    if (trimmed.isEmpty) return;
    baseUrl = trimmed;
    _hostResolved = true;
    _hostResolutionInFlight = null;
  }

  void resetHostResolution() {
    if (!_autoDetectHost) return;
    _hostResolved = false;
    _hostResolutionInFlight = null;
  }

  Future<void> _ensureDebugHostResolved() async {
    if (!_autoDetectHost || _hostResolved) return;
    if (_hostResolutionInFlight != null) {
      await _hostResolutionInFlight;
      return;
    }

    final candidates = kIsWeb
        ? (Uri.base.scheme == 'https'
            ? const ['https://localhost:7037', 'http://localhost:5013']
            : const ['http://localhost:5013', 'https://localhost:7037'])
        : const ['http://127.0.0.1:5013', 'http://10.0.2.2:5013'];
    _hostResolutionInFlight = _probeCandidateHosts(candidates);
    try {
      await _hostResolutionInFlight;
    } finally {
      _hostResolutionInFlight = null;
    }
  }

  Future<void> _probeCandidateHosts(List<String> candidates) async {
    for (final candidate in candidates) {
      try {
        final probe = await _http
            .get(Uri.parse('$candidate/api/health'))
            .timeout(const Duration(seconds: 2));
        if (probe.statusCode >= 200 && probe.statusCode < 500) {
          baseUrl = candidate;
          _hostResolved = true;
          return;
        }
      } catch (_) {
        // Try next candidate
      }
    }
    baseUrl = candidates.first;
  }

  Future<AuthUser?> getMe() async {
    final token = await _tokens.readAccessToken();
    final refresh = await _tokens.readRefreshToken();
    if ((token == null || token.isEmpty) && (refresh == null || refresh.isEmpty)) return null;
    try {
      final res = await _send('GET', '/api/auth/me', authRequired: true);
      if (res.statusCode == 200) {
        return AuthUser.fromJson(jsonDecode(res.body) as Map<String, dynamic>);
      }
      if (res.statusCode == 401) {
        await _tokens.clearTokens();
      }
      return null;
    } catch (_) {
      return null;
    }
  }

  Future<AuthUser> login(String email, String password) async {
    final res = await _send('POST', '/api/auth/login', body: {
      'email': email.trim(),
      'password': password,
    });
    return _handleAuthResponse(res);
  }

  Future<AuthUser> register(String email, String fullName, String password) async {
    final res = await _send('POST', '/api/auth/register', body: {
      'email': email.trim(),
      'fullName': fullName.trim(),
      'password': password,
    });
    return _handleAuthResponse(res);
  }

  Future<String?> getGoogleClientId() async {
    try {
      final res = await _send('GET', '/api/auth/google-config');
      if (res.statusCode != 200) return null;
      final json = jsonDecode(res.body) as Map<String, dynamic>;
      final enabled = json['enabled'] == true;
      final clientId = json['clientId']?.toString().trim() ?? '';
      return enabled && clientId.isNotEmpty ? clientId : null;
    } catch (_) {
      return null;
    }
  }

  Future<AuthUser> googleLogin(String idToken) async {
    final res = await _send('POST', '/api/auth/google', body: {
      'idToken': idToken,
    });
    return _handleAuthResponse(res);
  }

  Future<void> logout() async {
    try {
      final refresh = await _tokens.readRefreshToken();
      await _send(
        'POST',
        '/api/auth/logout',
        body: refresh != null && refresh.isNotEmpty ? {'refreshToken': refresh} : null,
      );
    } catch (_) {
      // Ignore network errors on logout
    } finally {
      await _tokens.clearTokens();
    }
  }

  Future<List<SpecialtyItem>> getSpecialties() async {
    final res = await _send('GET', '/api/directory/specialties');
    final list = jsonDecode(_ensureOk(res)) as List<dynamic>;
    return list.map((e) => SpecialtyItem.fromJson(e as Map<String, dynamic>)).toList();
  }

  Future<ClinicPulseItem?> getClinicPulse() async {
    try {
      final res = await _send('GET', '/api/directory/pulse');
      if (res.statusCode != 200) return null;
      return ClinicPulseItem.fromJson(jsonDecode(res.body) as Map<String, dynamic>);
    } catch (_) {
      return null;
    }
  }

  Future<List<DoctorItem>> getDoctors({String? specialtyId, String? search}) async {
    final query = <String, String>{};
    if (specialtyId != null && specialtyId.isNotEmpty) query['specialtyId'] = specialtyId;
    if (search != null && search.trim().isNotEmpty) query['search'] = search.trim();
    final res = await _send('GET', '/api/directory/doctors', query: query);
    final list = jsonDecode(_ensureOk(res)) as List<dynamic>;
    return list.map((e) => DoctorItem.fromJson(e as Map<String, dynamic>)).toList();
  }

  Future<List<TimeSlotItem>> getSlots(String doctorId, String dateIso) async {
    final res = await _send('GET', '/api/appointments/slots', query: {
      'doctorId': doctorId,
      'date': dateIso,
    });
    final list = jsonDecode(_ensureOk(res)) as List<dynamic>;
    return list.map((e) => TimeSlotItem.fromJson(e as Map<String, dynamic>)).toList();
  }

  Future<AppointmentItem> bookAppointment(String doctorId, String startAtUtc, String? reason) async {
    final res = await _send(
      'POST',
      '/api/appointments/',
      authRequired: true,
      body: {
        'doctorId': doctorId,
        'startAtUtc': startAtUtc,
        'reason': reason?.trim().isEmpty ?? true ? null : reason!.trim(),
      },
    );
    return AppointmentItem.fromJson(jsonDecode(_ensureOk(res)) as Map<String, dynamic>);
  }

  Future<List<AppointmentItem>> getMyAppointments() async {
    final res = await _send('GET', '/api/appointments/my', authRequired: true);
    final list = jsonDecode(_ensureOk(res)) as List<dynamic>;
    return list.map((e) => AppointmentItem.fromJson(e as Map<String, dynamic>)).toList();
  }

  Future<void> cancelAppointment(String id) async {
    final res = await _send(
      'PATCH',
      '/api/appointments/$id/status',
      authRequired: true,
      body: {'status': 'Cancelled'},
    );
    _ensureOk(res);
  }

  Future<List<MedicalRecordItem>> getMyRecords() async {
    final res = await _send('GET', '/api/records/my', authRequired: true);
    final list = jsonDecode(_ensureOk(res)) as List<dynamic>;
    return list.map((e) => MedicalRecordItem.fromJson(e as Map<String, dynamic>)).toList();
  }

  Future<List<NotificationItem>> getMyNotifications() async {
    final res = await _send('GET', '/api/notifications/my', authRequired: true);
    final list = jsonDecode(_ensureOk(res)) as List<dynamic>;
    return list.map((e) => NotificationItem.fromJson(e as Map<String, dynamic>)).toList();
  }

  Future<void> markNotificationRead(String id) async {
    final res = await _send('PATCH', '/api/notifications/$id/read', authRequired: true);
    _ensureOk(res);
  }

  Future<void> markAllNotificationsRead() async {
    final res = await _send('POST', '/api/notifications/read-all', authRequired: true);
    _ensureOk(res);
  }

  Future<AuthUser> _handleAuthResponse(http.Response res) async {
    final body = _ensureOk(res);
    final json = jsonDecode(body) as Map<String, dynamic>;
    final access = json['accessToken']?.toString() ?? '';
    final refresh = json['refreshToken']?.toString() ?? '';
    if (access.isNotEmpty && refresh.isNotEmpty) {
      await _tokens.saveTokens(access, refresh);
    }
    return AuthUser.fromJson(json);
  }

  String _ensureOk(http.Response res) {
    if (res.statusCode >= 200 && res.statusCode < 300) return res.body;
    String msg = switch (res.statusCode) {
      401 => 'Invalid credentials or expired session.',
      403 => 'You do not have permission for this action.',
      429 => 'Too many requests. Please wait a moment and try again.',
      _ => 'Request failed (${res.statusCode})',
    };
    try {
      final decoded = jsonDecode(res.body);
      if (decoded is Map<String, dynamic>) {
        final detail = decoded['detail']?.toString();
        if (detail != null && detail.isNotEmpty) {
          msg = detail;
        } else if (decoded['errors'] is Map<String, dynamic>) {
          final errors = decoded['errors'] as Map<String, dynamic>;
          final flat = <String>[];
          for (final entry in errors.values) {
            if (entry is List) {
              flat.addAll(entry.map((e) => e.toString()));
            }
          }
          if (flat.isNotEmpty) {
            msg = flat.first;
          } else if (decoded['title'] != null) {
            msg = decoded['title'].toString();
          }
        } else if (decoded['title'] != null) {
          msg = decoded['title'].toString();
        }
      }
    } catch (_) {}
    throw ApiException(res.statusCode, msg);
  }

  Future<http.Response> _send(
    String method,
    String path, {
    Map<String, String>? query,
    Object? body,
    bool authRequired = false,
    bool isRetry = false,
  }) async {
    await _ensureDebugHostResolved();
    final uri = Uri.parse('$baseUrl$path').replace(queryParameters: query?.isEmpty ?? true ? null : query);
    final headers = <String, String>{
      'Content-Type': 'application/json',
      'X-Client-Type': 'mobile',
    };

    if (authRequired) {
      final token = await _tokens.readAccessToken();
      if (token != null && token.isNotEmpty) {
        headers['Authorization'] = 'Bearer $token';
      }
    }

    final encoded = body == null ? null : jsonEncode(body);
    late http.Response res;
    try {
      switch (method) {
        case 'GET':
          res = await _http.get(uri, headers: headers).timeout(_requestTimeout);
          break;
        case 'POST':
          res = await _http.post(uri, headers: headers, body: encoded).timeout(_requestTimeout);
          break;
        case 'PATCH':
          res = await _http.patch(uri, headers: headers, body: encoded).timeout(_requestTimeout);
          break;
        default:
          throw UnsupportedError('Unsupported method $method');
      }
    } on TimeoutException {
      throw ApiException(
        0,
        kDebugMode
            ? 'Server timed out at $baseUrl. Ensure ClinicFlow.Server is running.'
            : 'Connection timed out. Please try again.',
      );
    } catch (e) {
      throw ApiException(
        0,
        kDebugMode
            ? 'Cannot reach server at $baseUrl: $e'
            : 'Unable to reach the clinic server. Please check your internet connection.',
      );
    }

    if (res.statusCode == 401 && authRequired && !isRetry && !_noRefreshPaths.contains(path)) {
      final refreshed = await _tryRefresh();
      if (refreshed) {
        return _send(method, path, query: query, body: body, authRequired: true, isRetry: true);
      }
    }
    return res;
  }

  Future<bool> _tryRefresh() async {
    if (_refreshInFlight != null) return _refreshInFlight!;
    _refreshInFlight = _performRefresh();
    try {
      return await _refreshInFlight!;
    } finally {
      _refreshInFlight = null;
    }
  }

  Future<bool> _performRefresh() async {
    final refresh = await _tokens.readRefreshToken();
    if (refresh == null || refresh.isEmpty) {
      await _tokens.clearTokens();
      onSessionExpired?.call();
      return false;
    }
    try {
      final res = await _send('POST', '/api/auth/refresh', body: {'refreshToken': refresh});
      if (res.statusCode != 200) {
        await _tokens.clearTokens();
        onSessionExpired?.call();
        return false;
      }
      final json = jsonDecode(res.body) as Map<String, dynamic>;
      final newAccess = json['accessToken']?.toString() ?? '';
      final newRefresh = json['refreshToken']?.toString() ?? '';
      if (newAccess.isEmpty || newRefresh.isEmpty) {
        await _tokens.clearTokens();
        onSessionExpired?.call();
        return false;
      }
      await _tokens.saveTokens(newAccess, newRefresh);
      return true;
    } catch (_) {
      return false;
    }
  }
}
