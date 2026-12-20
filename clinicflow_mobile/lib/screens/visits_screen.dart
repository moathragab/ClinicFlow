import 'package:material_ui/material_ui.dart';
import 'package:intl/intl.dart';
import 'package:qr_flutter/qr_flutter.dart';
import '../core/app_state.dart';
import '../core/living_palette.dart';
import '../core/models.dart';

class VisitsScreen extends StatelessWidget {
  final ClinicAppState state;
  final VoidCallback onRequireAuth;

  const VisitsScreen({super.key, required this.state, required this.onRequireAuth});

  void _openVisitSheet(BuildContext context, AppointmentItem appt) {
    final c = LivingPaletteScope.of(context);
    final t = state.i18n;
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: c.bg2,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(24))),
      builder: (ctx) => SafeArea(
        top: false,
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(20),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(t.t('visitDetails'), style: TextStyle(color: c.c1, fontSize: 15, fontWeight: FontWeight.w700)),
              const SizedBox(height: 6),
              Text(appt.code, style: TextStyle(color: c.cw, fontSize: 22, fontWeight: FontWeight.w800)),
              const SizedBox(height: 4),
              Text(
                '${state.isArabic ? appt.doctorNameAr : appt.doctorName} · ${t.room(appt.roomNumber)}',
                style: TextStyle(color: c.tMain, fontWeight: FontWeight.w600),
              ),
              Text(
                DateFormat('EEE, MMM d · HH:mm').format(appt.startAtUtc.toLocal()),
                style: TextStyle(color: c.tMuted, fontSize: 13),
              ),
              if (appt.reason != null && appt.reason!.isNotEmpty) ...[
                const SizedBox(height: 6),
                Text(appt.reason!, style: TextStyle(color: c.tMuted, fontSize: 12)),
              ],
              const SizedBox(height: 14),
              Container(
                padding: const EdgeInsets.all(10),
                decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(16)),
                child: QrImageView(data: appt.checkInToken, size: 144, backgroundColor: Colors.white),
              ),
              if (appt.status == 'Pending' || appt.status == 'Confirmed') ...[
                const SizedBox(height: 16),
                SizedBox(
                  width: double.infinity,
                  child: OutlinedButton(
                    style: OutlinedButton.styleFrom(
                      foregroundColor: const Color(0xFFFCA5A5),
                      side: const BorderSide(color: Color(0x66EF4444)),
                      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
                    ),
                    onPressed: () async {
                      final confirmed = await showDialog<bool>(
                        context: ctx,
                        builder: (dCtx) => AlertDialog(
                          backgroundColor: c.bg2,
                          title: Text(t.t('confirmCancelTitle'), style: TextStyle(color: c.tMain)),
                          content: Text(t.t('confirmCancelMsg'), style: TextStyle(color: c.tMuted)),
                          actions: [
                            TextButton(
                              onPressed: () => Navigator.pop(dCtx, false),
                              child: Text(t.t('confirmNo'), style: TextStyle(color: c.tMuted)),
                            ),
                            TextButton(
                              onPressed: () => Navigator.pop(dCtx, true),
                              child: Text(t.t('confirmYes'), style: const TextStyle(color: Color(0xFFFCA5A5))),
                            ),
                          ],
                        ),
                      );
                      if (confirmed != true) return;
                      if (ctx.mounted) Navigator.pop(ctx);
                      try {
                        await state.cancelAppointment(appt.id);
                      } catch (e) {
                        if (context.mounted) {
                          ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(e.toString())));
                        }
                      }
                    },
                    child: Text(t.t('cancelVisit')),
                  ),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    final t = state.i18n;

    if (state.user == null) {
      return Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: BentoGlassCard(
            padding: const EdgeInsets.all(22),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Icon(Icons.lock_outline_rounded, color: c.c1, size: 40),
                const SizedBox(height: 12),
                Text(
                  t.t('signInToViewVisits'),
                  textAlign: TextAlign.center,
                  style: TextStyle(color: c.tMain, fontSize: 16, fontWeight: FontWeight.w700),
                ),
                const SizedBox(height: 14),
                GlowButton(label: t.t('signIn'), onPressed: onRequireAuth),
              ],
            ),
          ),
        ),
      );
    }

    if (state.user!.role != 'Patient') {
      return Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: BentoGlassCard(
            padding: const EdgeInsets.all(22),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Icon(Icons.admin_panel_settings_rounded, color: c.c1, size: 40),
                const SizedBox(height: 12),
                Text(
                  t.t('roleWebNotice'),
                  textAlign: TextAlign.center,
                  style: TextStyle(color: c.tMuted, fontSize: 14),
                ),
              ],
            ),
          ),
        ),
      );
    }

    return RefreshIndicator(
      color: c.c1,
      onRefresh: state.loadPatientData,
      child: ListView(
        padding: const EdgeInsets.fromLTRB(16, 12, 16, 100),
        children: [
          Text(t.t('myVisits'), style: TextStyle(color: c.tMain, fontSize: 20, fontWeight: FontWeight.w800)),
          const SizedBox(height: 10),
          if (state.loadingPatientData && state.appointments.isEmpty)
            const Center(child: Padding(padding: EdgeInsets.all(24), child: CircularProgressIndicator()))
          else if (state.appointments.isEmpty)
            BentoGlassCard(child: Text(t.t('noVisits'), style: TextStyle(color: c.tMuted)))
          else
            ...state.appointments.map(
              (a) => Padding(
                padding: const EdgeInsets.only(bottom: 10),
                child: BentoGlassCard(
                  onTap: () => _openVisitSheet(context, a),
                  padding: const EdgeInsets.all(14),
                  child: Row(
                    children: [
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              children: [
                                Flexible(
                                  child: Text(
                                    a.code,
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                    style: TextStyle(color: c.c1, fontWeight: FontWeight.w800, fontSize: 15),
                                  ),
                                ),
                                const SizedBox(width: 8),
                                Container(
                                  padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                                  decoration: BoxDecoration(
                                    borderRadius: BorderRadius.circular(999),
                                    color: c.c1.withValues(alpha: 0.16),
                                  ),
                                  child: Text(t.status(a.status), style: TextStyle(color: c.c1, fontSize: 11, fontWeight: FontWeight.w700)),
                                ),
                              ],
                            ),
                            const SizedBox(height: 4),
                            Text(state.isArabic ? a.doctorNameAr : a.doctorName,
                                style: TextStyle(color: c.tMain, fontWeight: FontWeight.w700)),
                            Text(
                              '${DateFormat('MMM d · HH:mm').format(a.startAtUtc.toLocal())} · ${t.room(a.roomNumber)}',
                              style: TextStyle(color: c.tMuted, fontSize: 12),
                            ),
                          ],
                        ),
                      ),
                      const SizedBox(width: 10),
                      Container(
                        padding: const EdgeInsets.all(4),
                        decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(10)),
                        child: QrImageView(data: a.checkInToken, size: 54, backgroundColor: Colors.white),
                      ),
                    ],
                  ),
                ),
              ),
            ),
          const SizedBox(height: 16),
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Expanded(
                child: Text(t.t('notifications'), style: TextStyle(color: c.tMain, fontSize: 18, fontWeight: FontWeight.w800)),
              ),
              if (state.notifications.isNotEmpty)
                TextButton(
                  onPressed: () async {
                    try {
                      await state.markAllNotificationsRead();
                    } catch (_) {}
                  },
                  child: Text(t.t('markAllRead'), style: TextStyle(color: c.c1, fontSize: 12)),
                ),
            ],
          ),
          const SizedBox(height: 6),
          if (state.notifications.isEmpty)
            BentoGlassCard(
              padding: const EdgeInsets.all(14),
              child: Text(
                state.isArabic ? 'لا توجد إشعارات حالياً.' : 'No notifications yet.',
                style: TextStyle(color: c.tMuted, fontSize: 13),
              ),
            )
          else
            ...state.notifications.map(
            (n) => Padding(
              padding: const EdgeInsets.only(bottom: 8),
              child: BentoGlassCard(
                onTap: n.isRead
                    ? null
                    : () async {
                        try {
                          await state.markNotificationRead(n.id);
                        } catch (_) {}
                      },
                highlightBorder: !n.isRead,
                padding: const EdgeInsets.all(12),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      state.isArabic ? n.titleAr : n.title,
                      style: TextStyle(color: c.tMain, fontWeight: FontWeight.w700, fontSize: 13),
                    ),
                    const SizedBox(height: 2),
                    Text(
                      state.isArabic ? n.bodyAr : n.body,
                      style: TextStyle(color: c.tMuted, fontSize: 12),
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
}
