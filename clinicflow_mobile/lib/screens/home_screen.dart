import 'dart:math' as math;
import 'package:flutter/foundation.dart';
import 'package:material_ui/material_ui.dart';
import 'package:intl/intl.dart';
import 'package:qr_flutter/qr_flutter.dart';
import '../core/app_state.dart';
import '../core/living_palette.dart';
import '../core/models.dart';

class HomeScreen extends StatefulWidget {
  final ClinicAppState state;
  final void Function(int tabIndex, {DoctorItem? doctor}) onNavigate;

  const HomeScreen({super.key, required this.state, required this.onNavigate});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> with SingleTickerProviderStateMixin {
  late final AnimationController _ecgCtrl;

  @override
  void initState() {
    super.initState();
    _ecgCtrl = AnimationController(vsync: this, duration: const Duration(milliseconds: 6800))..repeat();
  }

  @override
  void dispose() {
    _ecgCtrl.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final state = widget.state;
    final onNavigate = widget.onNavigate;
    final c = LivingPaletteScope.of(context);
    final t = state.i18n;
    final pulse = state.pulse;

    final nowUtc = DateTime.now().toUtc();
    final upcoming = state.appointments
        .where((a) =>
            a.status != 'Cancelled' &&
            a.status != 'Completed' &&
            a.status != 'NoShow' &&
            a.endAtUtc.toUtc().isAfter(nowUtc))
        .toList()
      ..sort((a, b) => a.startAtUtc.compareTo(b.startAtUtc));
    final nextVisit = upcoming.isNotEmpty ? upcoming.first : null;
    final occupancy = pulse?.occupancyPercent ?? 0;
    final loadLevel = pulse?.loadLevel ?? 'calm';
    final loadText = switch (loadLevel) {
      'high' => state.isArabic ? 'ضغط مرتفع' : 'High Load',
      'moderate' => state.isArabic ? 'ضغط متوسط' : 'Moderate Load',
      _ => state.isArabic ? 'إشغال هادئ' : 'Calm Load',
    };
    final activeDocs = pulse?.activeDoctors ?? state.doctors.length;
    final activeSpecs = pulse?.activeSpecialties ?? state.specialties.length;

    return RefreshIndicator(
      color: c.c1,
      onRefresh: () async {
        await state.loadDirectory();
        await state.loadPatientData();
      },
      child: ListView(
        padding: const EdgeInsets.fromLTRB(16, 12, 16, 100),
        children: [
          // Greeting Hero Card
          BentoGlassCard(
            highlightBorder: true,
            padding: const EdgeInsets.all(18),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  state.user != null ? t.t('welcomeBack') : t.t('guestGreeting'),
                  style: TextStyle(color: c.tMuted, fontSize: 13, fontWeight: FontWeight.w600),
                ),
                const SizedBox(height: 4),
                Text(
                  state.user != null ? state.user!.fullName : t.t('calmCare'),
                  style: TextStyle(color: c.tMain, fontSize: 24, fontWeight: FontWeight.w800),
                ),
                const SizedBox(height: 14),
                GlowButton(
                  label: t.t('bookFirstVisit'),
                  onPressed: () => onNavigate(1),
                ),
              ],
            ),
          ),
          const SizedBox(height: 12),

          // Live Pulse & Slot Engine Telemetry Card (Matches Web)
          BentoGlassCard(
            padding: const EdgeInsets.all(16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            t.t('livePulse'),
                            style: TextStyle(color: c.tMuted, fontSize: 12, fontWeight: FontWeight.w600),
                          ),
                          const SizedBox(height: 4),
                          Text(
                            '$activeDocs ${t.t('activeSpecialistsCount')}',
                            style: TextStyle(color: c.tMain, fontSize: 18, fontWeight: FontWeight.w800),
                          ),
                          if (pulse != null) ...[
                            const SizedBox(height: 3),
                            Text(
                              state.isArabic
                                  ? '${pulse.availableSlots} متاح من ${pulse.totalSlots} · ${pulse.bookedSlots} محجوز'
                                  : '${pulse.availableSlots} of ${pulse.totalSlots} open · ${pulse.bookedSlots} booked',
                              style: TextStyle(color: c.c1, fontSize: 11, fontWeight: FontWeight.w600),
                            ),
                          ],
                        ],
                      ),
                    ),
                    SizedBox(
                      width: 58,
                      height: 58,
                      child: Stack(
                        alignment: Alignment.center,
                        children: [
                          CustomPaint(
                            size: const Size(58, 58),
                            painter: _OccupancyRingPainter(
                              fraction: occupancy / 100.0,
                              c1: c.c1,
                              cw: c.cw,
                            ),
                          ),
                          Text(
                            '$occupancy%',
                            style: TextStyle(color: c.tMain, fontSize: 12, fontWeight: FontWeight.w800),
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                SizedBox(
                  height: 56,
                  width: double.infinity,
                  child: AnimatedBuilder(
                    animation: _ecgCtrl,
                    builder: (context, _) => CustomPaint(
                      painter: EcgWavePainter(
                        c1: c.c1,
                        c2: c.c2,
                        cw: c.cw,
                        progress: _ecgCtrl.value,
                        loadLevel: loadLevel,
                      ),
                    ),
                  ),
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: Text(
                        '${t.t('occupancy')} · $loadText',
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: TextStyle(color: c.tMuted, fontSize: 12),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Text(
                      '$activeSpecs ${t.t('specialtiesCount')}',
                      style: TextStyle(color: c.c1, fontSize: 12, fontWeight: FontWeight.w700),
                    ),
                  ],
                ),
              ],
            ),
          ),
          const SizedBox(height: 14),

          // Next Visit QR Pass (or Web-Portal Notice for Doctor/Admin accounts)
          if (state.user != null && state.user!.role != 'Patient')
            BentoGlassCard(
              padding: const EdgeInsets.all(16),
              child: Row(
                children: [
                  Icon(Icons.medical_information_rounded, color: c.c1, size: 30),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Text(
                      t.t('roleWebNotice'),
                      style: TextStyle(color: c.tMuted, fontSize: 13),
                    ),
                  ),
                ],
              ),
            )
          else
            BentoGlassCard(
              padding: const EdgeInsets.all(16),
              child: nextVisit == null
                  ? Row(
                      children: [
                        Icon(Icons.qr_code_2_rounded, color: c.c1, size: 36),
                        const SizedBox(width: 12),
                        Expanded(
                          child: Text(
                            state.user == null ? t.t('signInToBook') : t.t('noUpcomingVisit'),
                            style: TextStyle(color: c.tMuted, fontSize: 13),
                          ),
                        ),
                      ],
                    )
                  : Row(
                      children: [
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(t.t('nextVisitQr'), style: TextStyle(color: c.cw, fontSize: 11, fontWeight: FontWeight.w700)),
                              const SizedBox(height: 4),
                              Text(
                                nextVisit.code,
                                style: TextStyle(color: c.tMain, fontSize: 18, fontWeight: FontWeight.w800),
                              ),
                              const SizedBox(height: 2),
                              Text(
                                state.isArabic ? nextVisit.doctorNameAr : nextVisit.doctorName,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: TextStyle(color: c.c1, fontSize: 13, fontWeight: FontWeight.w600),
                              ),
                              const SizedBox(height: 2),
                              Text(
                                '${DateFormat('MMM d · HH:mm').format(nextVisit.startAtUtc.toLocal())} · ${t.room(nextVisit.roomNumber)}',
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: TextStyle(color: c.tMuted, fontSize: 12),
                              ),
                            ],
                          ),
                        ),
                        const SizedBox(width: 10),
                        RepaintBoundary(
                          child: Container(
                            padding: const EdgeInsets.all(6),
                            decoration: BoxDecoration(
                              color: Colors.white,
                              borderRadius: BorderRadius.circular(12),
                            ),
                            child: QrImageView(
                              data: nextVisit.checkInToken,
                              size: 74,
                              backgroundColor: Colors.white,
                            ),
                          ),
                        ),
                      ],
                    ),
            ),
          const SizedBox(height: 14),

          // Quick Actions
          Text(t.t('quickActions'), style: TextStyle(color: c.tMain, fontSize: 16, fontWeight: FontWeight.w700)),
          const SizedBox(height: 10),
          Row(
            children: [
              Expanded(
                child: _QuickTile(
                  icon: Icons.calendar_month_rounded,
                  label: t.t('navBook'),
                  onTap: () => onNavigate(1),
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: _QuickTile(
                  icon: Icons.qr_code_scanner_rounded,
                  label: t.t('navVisits'),
                  onTap: () => onNavigate(2),
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: _QuickTile(
                  icon: Icons.folder_shared_rounded,
                  label: t.t('navVault'),
                  onTap: () => onNavigate(3),
                ),
              ),
            ],
          ),
          const SizedBox(height: 18),

          // Featured Doctors
          Row(
            children: [
              Expanded(
                child: Text(
                  t.t('topSpecialists'),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(color: c.tMain, fontSize: 16, fontWeight: FontWeight.w700),
                ),
              ),
              const SizedBox(width: 8),
              Text(
                '${state.doctors.length}',
                style: TextStyle(color: c.c1, fontWeight: FontWeight.w800),
              ),
            ],
          ),
          const SizedBox(height: 10),
          if (state.loadingDirectory)
            const Center(child: Padding(padding: EdgeInsets.all(24), child: CircularProgressIndicator()))
          else if (state.directoryError != null)
            _ServerRetryCard(state: state)
          else
            ...state.doctors.take(4).map(
                  (doc) => Padding(
                    padding: const EdgeInsets.only(bottom: 10),
                    child: BentoGlassCard(
                      onTap: () => onNavigate(1, doctor: doc),
                      padding: const EdgeInsets.all(14),
                      child: Row(
                        children: [
                          CircleAvatar(
                            radius: 22,
                            backgroundColor: c.c1.withValues(alpha: 0.2),
                            child: Text(
                              _doctorInitials(doc.fullName),
                              style: TextStyle(color: c.c1, fontWeight: FontWeight.w800),
                            ),
                          ),
                          const SizedBox(width: 12),
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  state.isArabic ? doc.fullNameAr : doc.fullName,
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                  style: TextStyle(color: c.tMain, fontWeight: FontWeight.w700, fontSize: 14),
                                ),
                                Text(
                                  '${state.isArabic ? doc.specialtyNameAr : doc.specialtyName} · ${t.room(doc.roomNumber)} · ${doc.yearsExperience} ${t.t('yrsExp')}',
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                  style: TextStyle(color: c.tMuted, fontSize: 12),
                                ),
                              ],
                            ),
                          ),
                          const SizedBox(width: 8),
                          Column(
                            crossAxisAlignment: CrossAxisAlignment.end,
                            children: [
                              Text('★ ${doc.rating.toStringAsFixed(1)}', style: TextStyle(color: c.cw, fontWeight: FontWeight.w700, fontSize: 12)),
                              Text('\$${doc.consultationFee.toStringAsFixed(0)}', style: TextStyle(color: c.c1, fontWeight: FontWeight.w700, fontSize: 13)),
                            ],
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
        ],
      ),
    );
  }

  String _doctorInitials(String fullName) {
    final cleaned = fullName.replaceFirst(RegExp(r'^Dr\.\s*', caseSensitive: false), '').trim();
    if (cleaned.isEmpty) return 'DR';
    return cleaned.characters.take(2).toString().toUpperCase();
  }
}

class _QuickTile extends StatelessWidget {
  final IconData icon;
  final String label;
  final VoidCallback onTap;

  const _QuickTile({required this.icon, required this.label, required this.onTap});

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    return BentoGlassCard(
      onTap: onTap,
      padding: const EdgeInsets.symmetric(vertical: 14, horizontal: 8),
      child: Column(
        children: [
          Icon(icon, color: c.c1, size: 24),
          const SizedBox(height: 6),
          Text(
            label,
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
            style: TextStyle(color: c.tMain, fontSize: 12, fontWeight: FontWeight.w700),
          ),
        ],
      ),
    );
  }
}

class _ServerRetryCard extends StatefulWidget {
  final ClinicAppState state;
  const _ServerRetryCard({required this.state});

  @override
  State<_ServerRetryCard> createState() => _ServerRetryCardState();
}

class _ServerRetryCardState extends State<_ServerRetryCard> {
  late final TextEditingController _urlCtrl;

  @override
  void initState() {
    super.initState();
    _urlCtrl = TextEditingController(text: widget.state.api.baseUrl);
  }

  @override
  void dispose() {
    _urlCtrl.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    final t = widget.state.i18n;
    return BentoGlassCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            widget.state.directoryError!,
            style: const TextStyle(color: Color(0xFFFCA5A5), fontSize: 13),
          ),
          const SizedBox(height: 10),
          if (kDebugMode) ...[
            TextField(
              controller: _urlCtrl,
              style: TextStyle(color: c.tMain, fontSize: 13),
              decoration: InputDecoration(
                labelText: widget.state.isArabic ? 'عنوان السيرفر' : 'Server URL',
                hintText: 'http://127.0.0.1:5013',
                labelStyle: TextStyle(color: c.tMuted, fontSize: 12),
                filled: true,
                fillColor: Colors.black.withValues(alpha: 0.28),
                contentPadding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
                enabledBorder: OutlineInputBorder(
                  borderRadius: BorderRadius.circular(12),
                  borderSide: BorderSide(color: c.c1.withValues(alpha: 0.25)),
                ),
                focusedBorder: OutlineInputBorder(
                  borderRadius: BorderRadius.circular(12),
                  borderSide: BorderSide(color: c.c1),
                ),
              ),
            ),
            const SizedBox(height: 10),
          ],
          GlowButton(
            label: t.t('retry'),
            onPressed: () {
              final text = kDebugMode ? _urlCtrl.text.trim() : '';
              if (text.isEmpty || text == widget.state.api.baseUrl) {
                widget.state.loadDirectory();
              } else {
                widget.state.updateServerUrl(text);
              }
            },
          ),
        ],
      ),
    );
  }
}

class _OccupancyRingPainter extends CustomPainter {
  final double fraction;
  final Color c1;
  final Color cw;

  const _OccupancyRingPainter({required this.fraction, required this.c1, required this.cw});

  @override
  void paint(Canvas canvas, Size size) {
    final center = Offset(size.width / 2, size.height / 2);
    final radius = (math.min(size.width, size.height) - 6) / 2;
    final rect = Rect.fromCircle(center: center, radius: radius);

    canvas.drawArc(
      rect,
      0,
      math.pi * 2,
      false,
      Paint()
        ..style = PaintingStyle.stroke
        ..strokeWidth = 5
        ..color = Colors.white.withValues(alpha: 0.1),
    );

    final clamped = fraction.clamp(0.0, 1.0);
    if (clamped > 0.001) {
      canvas.drawArc(
        rect,
        -math.pi / 2,
        math.pi * 2 * clamped,
        false,
        Paint()
          ..style = PaintingStyle.stroke
          ..strokeWidth = 5
          ..strokeCap = StrokeCap.round
          ..shader = LinearGradient(colors: [c1, cw]).createShader(rect),
      );
    }
  }

  @override
  bool shouldRepaint(covariant _OccupancyRingPainter oldDelegate) =>
      oldDelegate.fraction != fraction || oldDelegate.c1 != c1 || oldDelegate.cw != cw;
}
