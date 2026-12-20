import 'package:flutter/foundation.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'api_client.dart';
import 'google_auth.dart';
import 'i18n.dart';
import 'models.dart';
import 'realtime_client.dart';

class ClinicAppState extends ChangeNotifier {
  static const _langKey = 'clinicflow_mobile_lang';
  static const _apiUrlKey = 'clinicflow_mobile_api_url';
  static const String defaultGoogleWebClientId = String.fromEnvironment(
    'CLINICFLOW_GOOGLE_CLIENT_ID',
    defaultValue: '1078408892686-ambebrk8vc8dolv6q7irsjfo6c58rofg.apps.googleusercontent.com',
  );

  final ClinicApiClient api;
  late final ClinicRealtimeClient _realtime;

  bool isArabic = false;
  AuthUser? user;
  bool initialized = false;
  String? googleClientId = defaultGoogleWebClientId;
  int realtimeVersion = 0;

  bool loadingDirectory = false;
  String? directoryError;
  List<SpecialtyItem> specialties = [];
  List<DoctorItem> doctors = [];
  ClinicPulseItem? pulse;

  bool loadingPatientData = false;
  List<AppointmentItem> appointments = [];
  List<MedicalRecordItem> records = [];
  List<NotificationItem> notifications = [];

  ClinicAppState({ClinicApiClient? apiClient}) : api = apiClient ?? ClinicApiClient() {
    api.onSessionExpired = _handleSessionExpired;
    _realtime = ClinicRealtimeClient(
      api: api,
      onPulseChanged: () => _handleRealtimePulse(),
      onAppointmentUpdated: () => _handleRealtimeAppointment(),
      onMedicalRecordUpdated: () => loadPatientData(),
      onNotificationReceived: () => loadPatientData(),
      onDirectoryChanged: () => _handleRealtimeDirectory(),
    );
  }

  Future<void> _handleRealtimePulse() async {
    final p = await api.getClinicPulse();
    if (p != null) pulse = p;
    realtimeVersion++;
    notifyListeners();
  }

  Future<void> _handleRealtimeAppointment() async {
    await Future.wait([
      if (user != null) loadPatientData(),
      api.getClinicPulse().then((p) {
        if (p != null) pulse = p;
      }),
    ]);
    realtimeVersion++;
    notifyListeners();
  }

  Future<void> _handleRealtimeDirectory() async {
    await loadDirectory();
    realtimeVersion++;
    notifyListeners();
  }

  void _handleSessionExpired() {
    if (user == null && appointments.isEmpty && records.isEmpty && notifications.isEmpty) return;
    user = null;
    appointments = [];
    records = [];
    notifications = [];
    notifyListeners();
    _realtime.startOrReconnect();
  }

  @override
  void dispose() {
    _realtime.dispose();
    api.dispose();
    super.dispose();
  }

  AppI18n get i18n => AppI18n(isArabic);

  Future<void> bootstrap() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      isArabic = prefs.getString(_langKey) == 'ar';
      if (kDebugMode) {
        final savedUrl = prefs.getString(_apiUrlKey);
        if (savedUrl != null && savedUrl.trim().isNotEmpty) {
          api.setCustomBaseUrl(savedUrl);
        }
      }
    } catch (_) {}

    user = await api.getMe();
    initialized = true;
    notifyListeners();

    await loadDirectory();
    final serverGoogleId = await api.getGoogleClientId();
    if (serverGoogleId != null && serverGoogleId.isNotEmpty) {
      googleClientId = serverGoogleId;
      notifyListeners();
    }
    if (user != null) {
      await loadPatientData();
    }
    _realtime.startOrReconnect();
  }

  Future<void> updateServerUrl(String url) async {
    final normalized = url.trim().replaceAll(RegExp(r'/$'), '');
    if (normalized.isNotEmpty) {
      final parsed = Uri.tryParse(normalized);
      if (parsed == null || (parsed.scheme != 'http' && parsed.scheme != 'https') || parsed.host.isEmpty) {
        directoryError = isArabic ? 'رابط الخادم غير صالح.' : 'Invalid server URL.';
        notifyListeners();
        return;
      }
    }

    // Never send existing Bearer tokens to a newly entered server host
    if (user != null) {
      await logout();
    }

    if (normalized.isEmpty) {
      api.resetHostResolution();
      try {
        final prefs = await SharedPreferences.getInstance();
        await prefs.remove(_apiUrlKey);
      } catch (_) {}
    } else {
      api.setCustomBaseUrl(normalized);
      try {
        final prefs = await SharedPreferences.getInstance();
        await prefs.setString(_apiUrlKey, normalized);
      } catch (_) {}
    }
    await loadDirectory();
    final serverGoogleId = await api.getGoogleClientId();
    if (serverGoogleId != null && serverGoogleId.isNotEmpty) {
      googleClientId = serverGoogleId;
      notifyListeners();
    }
    _realtime.startOrReconnect();
  }

  Future<void> toggleLanguage() async {
    isArabic = !isArabic;
    notifyListeners();
    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.setString(_langKey, isArabic ? 'ar' : 'en');
    } catch (_) {}
  }

  Future<void> loadDirectory({String? specialtyId, String? search}) async {
    if (directoryError != null) {
      api.resetHostResolution();
    }
    loadingDirectory = doctors.isEmpty;
    directoryError = null;
    notifyListeners();

    try {
      final results = await Future.wait([
        if (specialties.isEmpty) api.getSpecialties() else Future.value(specialties),
        api.getDoctors(specialtyId: specialtyId, search: search),
        api.getClinicPulse(),
      ]);
      specialties = results[0] as List<SpecialtyItem>;
      doctors = results[1] as List<DoctorItem>;
      pulse = results[2] as ClinicPulseItem?;
    } catch (e) {
      directoryError = e.toString();
    } finally {
      loadingDirectory = false;
      notifyListeners();
    }
  }

  Future<void> loadPatientData() async {
    final current = user;
    if (current == null) return;
    loadingPatientData = true;
    notifyListeners();
    try {
      final isPatient = current.role == 'Patient';
      final futures = <Future<void>>[
        if (isPatient)
          api.getMyAppointments().then((v) => appointments = v).catchError((_) => appointments),
        if (isPatient)
          api.getMyRecords().then((v) => records = v).catchError((_) => records),
        api.getMyNotifications().then((v) => notifications = v).catchError((_) => notifications),
      ];
      if (!isPatient) {
        appointments = [];
        records = [];
      }
      await Future.wait(futures);
    } finally {
      loadingPatientData = false;
      notifyListeners();
    }
  }

  Future<void> login(String email, String password) async {
    user = await api.login(email, password);
    notifyListeners();
    _realtime.startOrReconnect();
    await loadPatientData();
  }

  Future<void> register(String email, String fullName, String password) async {
    user = await api.register(email, fullName, password);
    notifyListeners();
    _realtime.startOrReconnect();
    await loadPatientData();
  }

  Future<void> loginWithGoogleToken(String idToken) async {
    user = await api.googleLogin(idToken);
    notifyListeners();
    _realtime.startOrReconnect();
    await loadPatientData();
  }

  Future<void> logout() async {
    await GoogleAuthService.signOutQuietly();
    await api.logout();
    user = null;
    appointments = [];
    records = [];
    notifications = [];
    notifyListeners();
    _realtime.startOrReconnect();
  }

  Future<AppointmentItem> bookAppointment(String doctorId, String startAtUtc, String? reason) async {
    final appt = await api.bookAppointment(doctorId, startAtUtc, reason);
    await Future.wait([
      loadPatientData(),
      api.getClinicPulse().then((p) {
        if (p != null) pulse = p;
      }),
    ]);
    notifyListeners();
    return appt;
  }

  Future<void> cancelAppointment(String id) async {
    await api.cancelAppointment(id);
    await Future.wait([
      loadPatientData(),
      api.getClinicPulse().then((p) {
        if (p != null) pulse = p;
      }),
    ]);
    notifyListeners();
  }

  Future<void> markNotificationRead(String id) async {
    await api.markNotificationRead(id);
    notifications = notifications.map((n) => n.id == id ? n.copyWith(isRead: true) : n).toList();
    notifyListeners();
  }

  Future<void> markAllNotificationsRead() async {
    await api.markAllNotificationsRead();
    notifications = notifications.map((n) => n.copyWith(isRead: true)).toList();
    notifyListeners();
  }
}
