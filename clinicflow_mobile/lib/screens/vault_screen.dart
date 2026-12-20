import 'package:material_ui/material_ui.dart';
import 'package:intl/intl.dart';
import '../core/app_state.dart';
import '../core/living_palette.dart';
import '../core/models.dart';

class VaultScreen extends StatelessWidget {
  final ClinicAppState state;
  final VoidCallback onRequireAuth;

  const VaultScreen({super.key, required this.state, required this.onRequireAuth});

  String _resolveUrl(String url) {
    if (url.startsWith('http://') || url.startsWith('https://')) return url;
    final path = url.startsWith('/') ? url : '/$url';
    return '${state.api.baseUrl}$path';
  }

  bool _isImage(MedicalAttachmentItem att) {
    final name = att.fileName.toLowerCase();
    return att.contentType.startsWith('image/') ||
        name.endsWith('.png') ||
        name.endsWith('.jpg') ||
        name.endsWith('.jpeg') ||
        name.endsWith('.webp');
  }

  Future<void> _openImageDialog(BuildContext context, MedicalAttachmentItem att) async {
    final c = LivingPaletteScope.of(context);
    final t = state.i18n;
    final url = _resolveUrl(att.url);
    final headers = state.api.isSameOrigin(url) ? await state.api.authHeaders() : null;
    if (!context.mounted) return;
    showDialog<void>(
      context: context,
      builder: (ctx) => Dialog(
        backgroundColor: c.bg2,
        insetPadding: const EdgeInsets.all(16),
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(14),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Row(
                children: [
                  Expanded(
                    child: Text(
                      att.fileName,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(color: c.tMain, fontWeight: FontWeight.w700),
                    ),
                  ),
                  IconButton(
                    tooltip: t.t('closeModal'),
                    icon: Icon(Icons.close_rounded, color: c.tMuted),
                    onPressed: () => Navigator.pop(ctx),
                  ),
                ],
              ),
              const SizedBox(height: 8),
              ConstrainedBox(
                constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(ctx).height * 0.65),
                child: InteractiveViewer(
                  child: ClipRRect(
                    borderRadius: BorderRadius.circular(12),
                    child: Image.network(
                      url,
                      headers: headers,
                      fit: BoxFit.contain,
                      loadingBuilder: (_, child, progress) => progress == null
                          ? child
                          : Padding(
                              padding: const EdgeInsets.all(24),
                              child: CircularProgressIndicator(strokeWidth: 2, color: c.c1),
                            ),
                      errorBuilder: (_, _, _) => Padding(
                        padding: const EdgeInsets.all(24),
                        child: Text(t.t('imageLoadError'), style: TextStyle(color: c.tMuted, fontSize: 13)),
                      ),
                    ),
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  Future<void> _openRecordSheet(BuildContext context, MedicalRecordItem r) async {
    final c = LivingPaletteScope.of(context);
    final t = state.i18n;
    final headers = await state.api.authHeaders();
    if (!context.mounted) return;
    showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      backgroundColor: c.bg2,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(24))),
      builder: (ctx) => SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(20, 18, 20, 24),
          child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    Flexible(
                      child: Text(
                        r.appointmentCode,
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: TextStyle(color: c.c1, fontWeight: FontWeight.w800, fontSize: 15),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Text(DateFormat('MMM d, y').format(r.createdAtUtc.toLocal()), style: TextStyle(color: c.tMuted, fontSize: 12)),
                  ],
                ),
                const SizedBox(height: 6),
                Text(r.diagnosis, style: TextStyle(color: c.tMain, fontSize: 18, fontWeight: FontWeight.w800)),
                const SizedBox(height: 4),
                Text('${r.doctorName} · ${r.specialtyName}', style: TextStyle(color: c.c1, fontSize: 13)),
                if (r.clinicalNotes != null && r.clinicalNotes!.isNotEmpty) ...[
                  const SizedBox(height: 10),
                  Text(r.clinicalNotes!, style: TextStyle(color: c.tMuted, fontSize: 13)),
                ],
                const SizedBox(height: 12),
                Wrap(
                  spacing: 8,
                  runSpacing: 6,
                  children: [
                    if (r.bloodPressure != null) _VitalBadge(label: '${t.t('bpLabel')}: ${r.bloodPressure}', color: c.c1),
                    if (r.heartRateBpm != null) _VitalBadge(label: '${t.t('hrLabel')}: ${r.heartRateBpm} bpm', color: c.c2),
                    if (r.temperatureC != null) _VitalBadge(label: '${t.t('tempLabel')}: ${r.temperatureC} °C', color: c.cw),
                  ],
                ),
                if (r.prescriptions.isNotEmpty) ...[
                  const SizedBox(height: 14),
                  Divider(color: Colors.white.withValues(alpha: 0.12)),
                  Text(t.t('prescriptions'), style: TextStyle(color: c.cw, fontSize: 12, fontWeight: FontWeight.w700)),
                  const SizedBox(height: 6),
                  ...r.prescriptions.map(
                    (rx) => Padding(
                      padding: const EdgeInsets.only(bottom: 4),
                      child: Text(
                        '• ${rx.medicationName} (${rx.dosage}) — ${rx.frequency} · ${rx.durationDays} ${t.t('days')}',
                        style: TextStyle(color: c.tMain, fontSize: 13),
                      ),
                    ),
                  ),
                ],
                if (r.attachments.isNotEmpty) ...[
                  const SizedBox(height: 14),
                  Divider(color: Colors.white.withValues(alpha: 0.12)),
                  Text(t.t('attachments'), style: TextStyle(color: c.c1, fontSize: 12, fontWeight: FontWeight.w700)),
                  const SizedBox(height: 8),
                  ...r.attachments.map(
                    (att) => Padding(
                      padding: const EdgeInsets.only(bottom: 8),
                      child: BentoGlassCard(
                        padding: const EdgeInsets.all(10),
                        onTap: _isImage(att) ? () => _openImageDialog(context, att) : null,
                        child: Row(
                          children: [
                            if (_isImage(att))
                              ClipRRect(
                                borderRadius: BorderRadius.circular(8),
                                child: Image.network(
                                  _resolveUrl(att.url),
                                  headers: state.api.isSameOrigin(_resolveUrl(att.url)) ? headers : null,
                                  width: 44,
                                  height: 44,
                                  cacheWidth: 132,
                                  cacheHeight: 132,
                                  fit: BoxFit.cover,
                                  loadingBuilder: (_, child, progress) => progress == null
                                      ? child
                                      : SizedBox(
                                          width: 44,
                                          height: 44,
                                          child: Center(child: CircularProgressIndicator(strokeWidth: 1.8, color: c.c1)),
                                        ),
                                  errorBuilder: (_, _, _) => Icon(Icons.image_rounded, color: c.c1),
                                ),
                              )
                            else
                              Icon(Icons.description_rounded, color: c.c1),
                            const SizedBox(width: 10),
                            Expanded(
                              child: Text(
                                att.fileName,
                                maxLines: 2,
                                overflow: TextOverflow.ellipsis,
                                style: TextStyle(color: c.tMain, fontSize: 13, fontWeight: FontWeight.w600),
                              ),
                            ),
                            if (_isImage(att)) Icon(Icons.zoom_in_rounded, color: c.c1, size: 20),
                          ],
                        ),
                      ),
                    ),
                  ),
                ],
              ],
            ),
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
                Icon(Icons.verified_user_rounded, color: c.c1, size: 40),
                const SizedBox(height: 12),
                Text(t.t('medicalVault'), style: TextStyle(color: c.tMain, fontSize: 16, fontWeight: FontWeight.w700)),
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
          Text(t.t('medicalVault'), style: TextStyle(color: c.tMain, fontSize: 20, fontWeight: FontWeight.w800)),
          const SizedBox(height: 12),
          if (state.loadingPatientData && state.records.isEmpty)
            const Center(child: Padding(padding: EdgeInsets.all(24), child: CircularProgressIndicator()))
          else if (state.records.isEmpty)
            BentoGlassCard(child: Text(t.t('noRecords'), style: TextStyle(color: c.tMuted)))
          else
            ...state.records.map(
              (r) => Padding(
                padding: const EdgeInsets.only(bottom: 12),
                child: BentoGlassCard(
                  onTap: () => _openRecordSheet(context, r),
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Row(
                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                        children: [
                          Text(r.appointmentCode, style: TextStyle(color: c.c1, fontWeight: FontWeight.w800)),
                          Text(
                            DateFormat('MMM d, y').format(r.createdAtUtc.toLocal()),
                            style: TextStyle(color: c.tMuted, fontSize: 12),
                          ),
                        ],
                      ),
                      const SizedBox(height: 6),
                      Text(r.diagnosis, style: TextStyle(color: c.tMain, fontSize: 16, fontWeight: FontWeight.w700)),
                      if (r.clinicalNotes != null && r.clinicalNotes!.isNotEmpty) ...[
                        const SizedBox(height: 4),
                        Text(r.clinicalNotes!, style: TextStyle(color: c.tMuted, fontSize: 13)),
                      ],
                      const SizedBox(height: 10),
                      Wrap(
                        spacing: 8,
                        runSpacing: 6,
                        children: [
                          if (r.bloodPressure != null) _VitalBadge(label: '${t.t('bpLabel')}: ${r.bloodPressure}', color: c.c1),
                          if (r.heartRateBpm != null) _VitalBadge(label: '${t.t('hrLabel')}: ${r.heartRateBpm} bpm', color: c.c2),
                          if (r.temperatureC != null) _VitalBadge(label: '${t.t('tempLabel')}: ${r.temperatureC} °C', color: c.cw),
                        ],
                      ),
                      if (r.prescriptions.isNotEmpty) ...[
                        const SizedBox(height: 12),
                        Divider(color: Colors.white.withValues(alpha: 0.1)),
                        Text(t.t('prescriptions'), style: TextStyle(color: c.cw, fontSize: 12, fontWeight: FontWeight.w700)),
                        const SizedBox(height: 6),
                        ...r.prescriptions.map(
                          (rx) => Padding(
                            padding: const EdgeInsets.only(bottom: 4),
                            child: Text(
                              '• ${rx.medicationName} (${rx.dosage}) — ${rx.frequency} · ${rx.durationDays} ${t.t('days')}',
                              style: TextStyle(color: c.tMain, fontSize: 13),
                            ),
                          ),
                        ),
                      ],
                      if (r.attachments.isNotEmpty) ...[
                        const SizedBox(height: 10),
                        Divider(color: Colors.white.withValues(alpha: 0.1)),
                        Text(t.t('attachments'), style: TextStyle(color: c.c1, fontSize: 12, fontWeight: FontWeight.w700)),
                        const SizedBox(height: 6),
                        Wrap(
                          spacing: 8,
                          runSpacing: 6,
                          children: r.attachments
                              .map(
                                (att) => GestureDetector(
                                  onTap: _isImage(att) ? () => _openImageDialog(context, att) : null,
                                  child: Container(
                                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
                                    decoration: BoxDecoration(
                                      borderRadius: BorderRadius.circular(10),
                                      color: Colors.white.withValues(alpha: 0.06),
                                      border: Border.all(color: c.c1.withValues(alpha: 0.3)),
                                    ),
                                    child: Row(
                                      mainAxisSize: MainAxisSize.min,
                                      children: [
                                        if (_isImage(att)) ...[
                                          Icon(Icons.image_rounded, size: 15, color: c.c1),
                                          const SizedBox(width: 5),
                                        ],
                                        ConstrainedBox(
                                          constraints: const BoxConstraints(maxWidth: 210),
                                          child: Text(
                                            att.fileName,
                                            maxLines: 1,
                                            overflow: TextOverflow.ellipsis,
                                            style: TextStyle(color: c.tMain, fontSize: 12),
                                          ),
                                        ),
                                      ],
                                    ),
                                  ),
                                ),
                              )
                              .toList(),
                        ),
                      ],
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

class _VitalBadge extends StatelessWidget {
  final String label;
  final Color color;
  const _VitalBadge({required this.label, required this.color});

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(999),
        color: color.withValues(alpha: 0.15),
        border: Border.all(color: color.withValues(alpha: 0.38)),
      ),
      child: Text(label, style: TextStyle(color: color, fontSize: 12, fontWeight: FontWeight.w700)),
    );
  }
}
