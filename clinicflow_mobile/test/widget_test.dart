import 'dart:convert';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:clinicflow_mobile/core/api_client.dart';
import 'package:clinicflow_mobile/core/app_state.dart';
import 'package:clinicflow_mobile/core/living_palette.dart';
import 'package:clinicflow_mobile/core/token_storage.dart';
import 'package:clinicflow_mobile/main.dart';

void main() {
  test('LivingColors smoothly interpolates across all 3 phases', () {
    final sage = LivingColors.fromT(0.0);
    final ocean = LivingColors.fromT(1 / 3);
    final espresso = LivingColors.fromT(2 / 3);

    expect(sage.c1, const Color(0xFF2DD4BF));
    expect(ocean.c1, const Color(0xFF38BDF8));
    expect(espresso.c1, const Color(0xFFE6B88A));
  });

  testWidgets('ClinicFlowMobileApp renders Home, Doctors, and toggles EN/AR', (tester) async {
    final jsonHeaders = {'content-type': 'application/json; charset=utf-8'};
    String? requestedSlotDate;
    final mockClient = MockClient((req) async {
      if (req.url.path == '/api/directory/specialties') {
        return http.Response(
          jsonEncode([
            {'id': 's1', 'name': 'Cardiology', 'nameAr': 'أمراض القلب', 'slug': 'cardiology', 'activeDoctorCount': 1}
          ]),
          200,
          headers: jsonHeaders,
        );
      }
      if (req.url.path == '/api/directory/doctors') {
        return http.Response(
          jsonEncode([
            {
              'id': 'd1',
              'userId': 'u1',
              'specialtyId': 's1',
              'specialtyName': 'Cardiology',
              'specialtyNameAr': 'أمراض القلب',
              'fullName': 'Dr. Layla Mansour',
              'fullNameAr': 'د. ليلى منصور',
              'bio': 'Senior Cardiologist',
              'bioAr': 'استشارية أمراض القلب',
              'roomNumber': 'Room 204',
              'consultationFee': 45,
              'yearsExperience': 12,
              'rating': 4.9,
              'reviewCount': 142,
            }
          ]),
          200,
          headers: jsonHeaders,
        );
      }
      if (req.url.path == '/api/directory/pulse') {
        return http.Response(
          jsonEncode({
            'activeDoctors': 14,
            'activeSpecialties': 8,
            'targetDate': '2026-12-20',
            'totalSlots': 20,
            'bookedSlots': 5,
            'availableSlots': 15,
            'occupancyPercent': 75,
            'loadLevel': 'calm',
          }),
          200,
          headers: jsonHeaders,
        );
      }
      if (req.url.path == '/api/appointments/slots') {
        requestedSlotDate = req.url.queryParameters['date'];
        return http.Response(
          jsonEncode([
            {
              'startAtUtc': '2026-12-20T09:00:00Z',
              'endAtUtc': '2026-12-20T09:30:00Z',
              'label': '09:00 AM',
              'isAvailable': true,
            }
          ]),
          200,
          headers: jsonHeaders,
        );
      }
      return http.Response('[]', 200, headers: jsonHeaders);
    });

    final api = ClinicApiClient(
      baseUrl: 'https://localhost:7037',
      httpClient: mockClient,
      tokenStorage: InMemoryTokenStorage(),
    );
    final state = ClinicAppState(apiClient: api);
    await state.loadDirectory();

    await tester.pumpWidget(ClinicFlowMobileApp(appState: state));
    await tester.pump();

    expect(state.directoryError, isNull);
    expect(state.doctors.length, 1);
    expect(find.text('ClinicFlow'), findsOneWidget);
    expect(find.byType(ListView), findsOneWidget);

    expect(find.text('Live Pulse & Slot Engine'), findsOneWidget);
    expect(find.text('75%'), findsOneWidget);
    expect(find.text('15 of 20 open · 5 booked'), findsOneWidget);
    await tester.drag(find.byType(ListView), const Offset(0, -520));
    await tester.pump();
    expect(find.text('Dr. Layla Mansour'), findsOneWidget);

    await tester.tap(find.text('العربية'));
    await tester.pump();
    expect(find.text('د. ليلى منصور'), findsOneWidget);

    await tester.tap(find.text('د. ليلى منصور'));
    await tester.pump();
    await tester.pump();

    final now = DateTime.now();
    final tomorrow = DateTime(now.year, now.month, now.day).add(const Duration(days: 1));
    final expectedDate =
        '${tomorrow.year}-${tomorrow.month.toString().padLeft(2, '0')}-${tomorrow.day.toString().padLeft(2, '0')}';
    expect(requestedSlotDate, expectedDate);
  });

  testWidgets('Bottom dock fits 360px mobile screen without clipping in EN and AR', (tester) async {
    await tester.binding.setSurfaceSize(const Size(360, 740));
    addTearDown(() => tester.binding.setSurfaceSize(null));

    final mockClient = MockClient((req) async => http.Response('[]', 200));
    final api = ClinicApiClient(
      baseUrl: 'https://localhost:7037',
      httpClient: mockClient,
      tokenStorage: InMemoryTokenStorage(),
    );
    final state = ClinicAppState(apiClient: api);
    await state.loadDirectory();

    await tester.pumpWidget(ClinicFlowMobileApp(appState: state));
    await tester.pump();

    for (final label in ['Home', 'Book', 'Visits', 'Vault']) {
      final finder = find.text(label);
      expect(finder, findsWidgets);
      final rect = tester.getRect(finder.last);
      expect(rect.left >= 0 && rect.right <= 360, isTrue, reason: '$label outside 360px bounds: $rect');
    }

    await tester.tap(find.text('العربية'));
    await tester.pump();

    for (final label in ['الرئيسية', 'حجز', 'مواعيدي', 'سجلي']) {
      final finder = find.text(label);
      expect(finder, findsWidgets);
      final rect = tester.getRect(finder.last);
      expect(rect.left >= 0 && rect.right <= 360, isTrue, reason: '$label outside 360px bounds: $rect');
    }

    await tester.tap(find.text('مواعيدي').last);
    await tester.pump();
    await tester.tap(find.text('سجلي').last);
    await tester.pump();
    await tester.tap(find.text('تسجيل الدخول').first);
    await tester.pump();
    expect(find.text('المتابعة باستخدام جوجل'), findsOneWidget);

    await tester.tap(find.text('EN'));
    await tester.pump();
    expect(find.text('Continue with Google'), findsOneWidget);
    expect(find.text('Demo Accounts — Instant Role Preview'), findsOneWidget);
    expect(find.text('Patient (Omar)'), findsOneWidget);
    expect(find.text('Patient (Sara)'), findsOneWidget);

    await tester.drag(find.byType(ListView), const Offset(0, -180));
    await tester.pump();
    await tester.tap(find.text('Patient (Sara)'));
    await tester.pump();
    expect(find.text('sara.patient@clinicflow.dev'), findsOneWidget);
    await tester.tap(find.text('Patient (Omar)'));
    await tester.pump();
    expect(tester.widget<EditableText>(find.byType(EditableText).first).controller.text, 'patient@clinicflow.dev');

    // Simulate finger touch & drag across the screen to trigger TouchGlassOverlay
    final gesture = await tester.startGesture(const Offset(180, 300));
    await tester.pump(const Duration(milliseconds: 80));
    expect(find.byType(TouchGlassOverlay), findsOneWidget);
    await gesture.moveBy(const Offset(40, 60));
    await tester.pump(const Duration(milliseconds: 80));
    await gesture.up();
    await tester.pump(const Duration(milliseconds: 300));
  });

  test('ClinicApiClient.googleLogin sends idToken and stores session tokens', () async {
    final mockClient = MockClient((req) async {
      if (req.url.path == '/api/auth/google') {
        final body = jsonDecode(req.body) as Map<String, dynamic>;
        expect(body['idToken'], 'fake-google-id-token');
        return http.Response(
          jsonEncode({
            'id': 'u-google-1',
            'email': 'google.user@gmail.com',
            'fullName': 'Google User',
            'role': 'Patient',
            'accessToken': 'jwt-access-123',
            'refreshToken': 'refresh-456',
          }),
          200,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }
      return http.Response('{}', 404);
    });

    final storage = InMemoryTokenStorage();
    final api = ClinicApiClient(
      baseUrl: 'https://localhost:7037',
      httpClient: mockClient,
      tokenStorage: storage,
    );
    final user = await api.googleLogin('fake-google-id-token');
    expect(user.email, 'google.user@gmail.com');
    expect(await storage.readAccessToken(), 'jwt-access-123');
    expect(await storage.readRefreshToken(), 'refresh-456');
  });
}
