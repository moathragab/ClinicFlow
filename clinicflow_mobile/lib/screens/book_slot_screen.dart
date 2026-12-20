import 'dart:async';
import 'package:material_ui/material_ui.dart';
import 'package:intl/intl.dart';
import 'package:qr_flutter/qr_flutter.dart';
import '../core/app_state.dart';
import '../core/living_palette.dart';
import '../core/models.dart';

class BookSlotScreen extends StatefulWidget {
  final ClinicAppState state;
  final DoctorItem? initialDoctor;
  final VoidCallback onRequireAuth;

  const BookSlotScreen({
    super.key,
    required this.state,
    this.initialDoctor,
    required this.onRequireAuth,
  });

  @override
  State<BookSlotScreen> createState() => _BookSlotScreenState();
}

class _BookSlotScreenState extends State<BookSlotScreen> {
  String? _selectedSpecialtyId;
  DoctorItem? _selectedDoctor;
  late DateTime _selectedDate;
  List<TimeSlotItem> _slots = [];
  TimeSlotItem? _selectedSlot;
  bool _loadingSlots = false;
  bool _booking = false;

  final _searchCtrl = TextEditingController();
  final _reasonCtrl = TextEditingController();
  Timer? _debounce;
  int _slotsReqId = 0;
  int _lastRealtimeVersion = 0;

  DateTime get _today => DateTime(DateTime.now().year, DateTime.now().month, DateTime.now().day);
  DateTime get _tomorrow => _today.add(const Duration(days: 1));
  DateTime get _nextWorkday {
    var d = _tomorrow;
    while (d.weekday == DateTime.friday || d.weekday == DateTime.saturday) {
      d = d.add(const Duration(days: 1));
    }
    return d;
  }

  @override
  void initState() {
    super.initState();
    _selectedDate = _nextWorkday;
    _lastRealtimeVersion = widget.state.realtimeVersion;
    _applyInitialSelection();
  }

  @override
  void didUpdateWidget(covariant BookSlotScreen oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (widget.initialDoctor != null && widget.initialDoctor?.id != oldWidget.initialDoctor?.id) {
      _applyInitialSelection();
    } else if (_selectedDoctor == null && widget.state.doctors.isNotEmpty) {
      _applyInitialSelection();
    } else if (widget.state.realtimeVersion != _lastRealtimeVersion) {
      _lastRealtimeVersion = widget.state.realtimeVersion;
      _loadSlots(silent: true);
    }
  }

  void _applyInitialSelection() {
    if (widget.initialDoctor != null) {
      _selectedSpecialtyId = widget.initialDoctor!.specialtyId;
      _selectedDoctor = widget.initialDoctor;
      _loadSlots();
    } else if (_selectedDoctor == null && widget.state.doctors.isNotEmpty) {
      _selectedDoctor = widget.state.doctors.first;
      _loadSlots();
    }
  }

  @override
  void dispose() {
    _debounce?.cancel();
    _searchCtrl.dispose();
    _reasonCtrl.dispose();
    super.dispose();
  }

  List<DoctorItem> _filteredDoctors() {
    final q = _searchCtrl.text.trim().toLowerCase();
    return widget.state.doctors.where((d) {
      if (_selectedSpecialtyId != null && d.specialtyId != _selectedSpecialtyId) {
        return false;
      }
      if (q.isEmpty) return true;
      return d.fullName.toLowerCase().contains(q) ||
          d.fullNameAr.toLowerCase().contains(q) ||
          d.specialtyName.toLowerCase().contains(q) ||
          d.specialtyNameAr.toLowerCase().contains(q);
    }).toList();
  }

  void _syncSelectedDoctorAfterFilter() {
    final filtered = _filteredDoctors();
    if (filtered.isEmpty) {
      setState(() {
        _selectedDoctor = null;
        _slots = [];
        _selectedSlot = null;
      });
      return;
    }
    final stillVisible = _selectedDoctor != null && filtered.any((d) => d.id == _selectedDoctor!.id);
    if (!stillVisible) {
      setState(() {
        _selectedDoctor = filtered.first;
        _selectedSlot = null;
      });
      _loadSlots();
    } else {
      setState(() {});
    }
  }

  void _onSearchChanged(String val) {
    _debounce?.cancel();
    _debounce = Timer(const Duration(milliseconds: 180), () {
      if (!mounted) return;
      _syncSelectedDoctorAfterFilter();
    });
  }

  Future<void> _selectSpecialty(String? specId) async {
    setState(() {
      _selectedSpecialtyId = specId;
      _selectedSlot = null;
    });
    _syncSelectedDoctorAfterFilter();
  }

  Future<void> _loadSlots({bool silent = false}) async {
    final doc = _selectedDoctor;
    if (doc == null) return;
    final reqId = ++_slotsReqId;
    if (!silent) {
      setState(() {
        _loadingSlots = true;
        _selectedSlot = null;
      });
    }
    try {
      final dateStr = DateFormat('yyyy-MM-dd').format(_selectedDate);
      final list = await widget.state.api.getSlots(doc.id, dateStr);
      if (mounted && reqId == _slotsReqId) {
        setState(() {
          _slots = list;
          if (_selectedSlot != null && !list.any((s) => s.startAtUtc == _selectedSlot!.startAtUtc && s.isAvailable)) {
            _selectedSlot = null;
          }
        });
      }
    } catch (_) {
      if (mounted && reqId == _slotsReqId && !silent) setState(() => _slots = []);
    } finally {
      if (mounted && reqId == _slotsReqId && !silent) setState(() => _loadingSlots = false);
    }
  }

  Future<void> _pickCalendarDate() async {
    final picked = await showModalBottomSheet<DateTime>(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => _GlassCalendarSheet(
        initialDate: _selectedDate,
        minDate: _today,
        maxDate: _today.add(const Duration(days: 60)),
        isArabic: widget.state.isArabic,
      ),
    );
    if (!mounted) return;
    if (picked != null) {
      setState(() => _selectedDate = picked);
      _loadSlots();
    }
  }

  Future<void> _book() async {
    if (widget.state.user == null) {
      widget.onRequireAuth();
      return;
    }
    final doc = _selectedDoctor;
    final slot = _selectedSlot;
    if (doc == null || slot == null) return;

    setState(() => _booking = true);
    try {
      final appt = await widget.state.bookAppointment(doc.id, slot.startAtUtc, _reasonCtrl.text);
      if (!mounted) return;
      _reasonCtrl.clear();
      await _loadSlots();
      if (!mounted) return;
      _showConfirmedSheet(appt);
    } catch (e) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(e.toString())));
    } finally {
      if (mounted) setState(() => _booking = false);
    }
  }

  void _showConfirmedSheet(AppointmentItem appt) {
    final c = LivingPaletteScope.of(context);
    final t = widget.state.i18n;
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: c.bg2,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(24))),
      builder: (_) => SafeArea(
        top: false,
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(20),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(t.t('bookingConfirmed'), style: TextStyle(color: c.c2, fontSize: 18, fontWeight: FontWeight.w800)),
              const SizedBox(height: 8),
              Text(appt.code, style: TextStyle(color: c.cw, fontSize: 22, fontWeight: FontWeight.w800)),
            const SizedBox(height: 4),
            Text(
              '${widget.state.isArabic ? appt.doctorNameAr : appt.doctorName} · ${t.room(appt.roomNumber)}',
              style: TextStyle(color: c.tMuted),
            ),
            const SizedBox(height: 16),
            Container(
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(16)),
              child: QrImageView(data: appt.checkInToken, size: 150, backgroundColor: Colors.white),
            ),
            const SizedBox(height: 16),
          ],
        ),
      ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    final t = widget.state.i18n;
    final docs = _filteredDoctors();

    return ListView(
      padding: const EdgeInsets.fromLTRB(16, 12, 16, 100),
      children: [
        TextField(
          controller: _searchCtrl,
          onChanged: _onSearchChanged,
          style: TextStyle(color: c.tMain, fontSize: 14),
          decoration: InputDecoration(
            prefixIcon: Icon(Icons.search_rounded, color: c.c1),
            hintText: t.t('searchDoctors'),
            hintStyle: TextStyle(color: c.tSubtle),
            filled: true,
            fillColor: c.glassTint.withValues(alpha: 0.72),
            border: OutlineInputBorder(borderRadius: BorderRadius.circular(16), borderSide: BorderSide(color: c.c1.withValues(alpha: 0.2))),
            enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(16), borderSide: BorderSide(color: c.c1.withValues(alpha: 0.2))),
          ),
        ),
        const SizedBox(height: 10),

        // Specialty Chips
        SizedBox(
          height: 44,
          child: ListView(
            scrollDirection: Axis.horizontal,
            children: [
              _ChipPill(
                label: t.t('allSpecialties'),
                active: _selectedSpecialtyId == null,
                onTap: () => _selectSpecialty(null),
              ),
              ...widget.state.specialties.map(
                (sp) => Padding(
                  padding: const EdgeInsetsDirectional.only(start: 8),
                  child: _ChipPill(
                    label: '${widget.state.isArabic ? sp.nameAr : sp.name} (${sp.activeDoctorCount})',
                    active: _selectedSpecialtyId == sp.id,
                    onTap: () => _selectSpecialty(sp.id),
                  ),
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: 14),

        // Doctor Picker
        SizedBox(
          height: 132,
          child: docs.isEmpty
              ? Center(child: Text(t.t('noDoctors'), style: TextStyle(color: c.tMuted)))
              : ListView.separated(
                  scrollDirection: Axis.horizontal,
                  itemCount: docs.length,
                  separatorBuilder: (_, _) => const SizedBox(width: 10),
                  itemBuilder: (_, i) {
                    final doc = docs[i];
                    final selected = _selectedDoctor?.id == doc.id;
                    return SizedBox(
                      width: 250,
                      child: BentoGlassCard(
                        highlightBorder: selected,
                        padding: const EdgeInsets.all(12),
                        onTap: () {
                          setState(() => _selectedDoctor = doc);
                          _loadSlots();
                        },
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          mainAxisAlignment: MainAxisAlignment.spaceBetween,
                          children: [
                            Text(
                              widget.state.isArabic ? doc.fullNameAr : doc.fullName,
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: TextStyle(color: c.tMain, fontWeight: FontWeight.w700, fontSize: 14),
                            ),
                            Text(
                              widget.state.isArabic ? doc.specialtyNameAr : doc.specialtyName,
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: TextStyle(color: c.c1, fontSize: 12, fontWeight: FontWeight.w600),
                            ),
                            Row(
                              children: [
                                Expanded(
                                  child: Text(
                                    t.room(doc.roomNumber),
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                    style: TextStyle(color: c.tMuted, fontSize: 11),
                                  ),
                                ),
                                const SizedBox(width: 8),
                                Text(
                                  '★ ${doc.rating.toStringAsFixed(1)} · \$${doc.consultationFee.toStringAsFixed(0)}',
                                  style: TextStyle(color: c.cw, fontWeight: FontWeight.w700, fontSize: 12),
                                ),
                              ],
                            ),
                          ],
                        ),
                      ),
                    );
                  },
                ),
        ),
        const SizedBox(height: 14),

        if (_selectedDoctor != null) ...[
          BentoGlassCard(
            padding: const EdgeInsets.all(16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  widget.state.isArabic
                      ? (_selectedDoctor!.bioAr.isNotEmpty ? _selectedDoctor!.bioAr : _selectedDoctor!.bio)
                      : _selectedDoctor!.bio,
                  style: TextStyle(color: c.tMuted, fontSize: 13),
                ),
                const SizedBox(height: 14),
                Row(
                  children: [
                    Expanded(
                      child: Text(t.t('chooseDate'), style: TextStyle(color: c.tMain, fontWeight: FontWeight.w700)),
                    ),
                    GestureDetector(
                      onTap: _pickCalendarDate,
                      child: Container(
                        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 7),
                        decoration: BoxDecoration(
                          borderRadius: BorderRadius.circular(12),
                          color: Colors.black.withValues(alpha: 0.34),
                          border: Border.all(color: c.c1.withValues(alpha: 0.38)),
                        ),
                        child: Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            Icon(Icons.calendar_month_rounded, size: 16, color: c.c1),
                            const SizedBox(width: 6),
                            Text(
                              DateFormat('yyyy-MM-dd').format(_selectedDate),
                              style: TextStyle(color: c.tMain, fontWeight: FontWeight.w700, fontSize: 12),
                            ),
                            const SizedBox(width: 4),
                            Icon(Icons.keyboard_arrow_down_rounded, size: 16, color: c.tMuted),
                          ],
                        ),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 8),
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: [
                    _ChipPill(
                      label: t.t('today'),
                      active: _selectedDate == _today,
                      onTap: () {
                        setState(() => _selectedDate = _today);
                        _loadSlots();
                      },
                    ),
                    _ChipPill(
                      label: t.t('tomorrow'),
                      active: _selectedDate == _tomorrow,
                      onTap: () {
                        setState(() => _selectedDate = _tomorrow);
                        _loadSlots();
                      },
                    ),
                    _ChipPill(
                      label: t.t('nextWorkday'),
                      active: _selectedDate == _nextWorkday && _nextWorkday != _tomorrow,
                      onTap: () {
                        setState(() => _selectedDate = _nextWorkday);
                        _loadSlots();
                      },
                    ),
                  ],
                ),
                const SizedBox(height: 14),
                Text(t.t('availableSlots'), style: TextStyle(color: c.tMain, fontWeight: FontWeight.w700)),
                const SizedBox(height: 10),
                if (_loadingSlots)
                  const Center(child: Padding(padding: EdgeInsets.all(16), child: CircularProgressIndicator()))
                else if (_slots.isEmpty)
                  Text(t.t('noSlots'), style: TextStyle(color: c.tMuted, fontSize: 13))
                else
                  Wrap(
                    spacing: 8,
                    runSpacing: 8,
                    children: _slots.map((s) {
                      final active = _selectedSlot?.startAtUtc == s.startAtUtc;
                      return GestureDetector(
                        onTap: s.isAvailable ? () => setState(() => _selectedSlot = s) : null,
                        child: Opacity(
                          opacity: s.isAvailable ? 1 : 0.35,
                          child: Container(
                            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
                            decoration: BoxDecoration(
                              borderRadius: BorderRadius.circular(11),
                              color: active ? c.c1 : Colors.white.withValues(alpha: 0.06),
                              border: Border.all(color: active ? c.c1 : Colors.white.withValues(alpha: 0.12)),
                            ),
                            child: Text(
                              t.slotLabel(s.label),
                              style: TextStyle(
                                color: active ? const Color(0xFF051113) : c.tMain,
                                fontWeight: FontWeight.w700,
                                fontSize: 12,
                              ),
                            ),
                          ),
                        ),
                      );
                    }).toList(),
                  ),
                const SizedBox(height: 14),
                TextField(
                  controller: _reasonCtrl,
                  style: TextStyle(color: c.tMain, fontSize: 14),
                  decoration: InputDecoration(
                    hintText: t.t('reasonHint'),
                    hintStyle: TextStyle(color: c.tSubtle),
                    filled: true,
                    fillColor: Colors.black.withValues(alpha: 0.3),
                    border: OutlineInputBorder(borderRadius: BorderRadius.circular(14)),
                  ),
                ),
                const SizedBox(height: 14),
                if (widget.state.user != null && widget.state.user!.role != 'Patient')
                  Text(
                    widget.state.isArabic
                        ? 'الحجز متاح لحسابات المرضى فقط.'
                        : 'Booking is available for Patient accounts only.',
                    style: TextStyle(color: c.cw, fontSize: 13, fontWeight: FontWeight.w600),
                  )
                else
                  GlowButton(
                    label: widget.state.user == null ? t.t('signInToBook') : t.t('confirmBooking'),
                    loading: _booking,
                    onPressed: (widget.state.user == null || _selectedSlot != null) ? _book : null,
                  ),
              ],
            ),
          ),
        ],
      ],
    );
  }
}

class _ChipPill extends StatelessWidget {
  final String label;
  final bool active;
  final VoidCallback onTap;

  const _ChipPill({required this.label, required this.active, required this.onTap});

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    return GestureDetector(
      onTap: onTap,
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(999),
          gradient: active ? LinearGradient(colors: [c.c1, c.c2, c.cw]) : null,
          color: active ? null : Colors.white.withValues(alpha: 0.06),
          border: Border.all(color: active ? Colors.transparent : c.c1.withValues(alpha: 0.25)),
        ),
        child: Text(
          label,
          style: TextStyle(
            color: active ? const Color(0xFF051113) : c.tMain,
            fontSize: 12,
            fontWeight: FontWeight.w700,
          ),
        ),
      ),
    );
  }
}

class _GlassCalendarSheet extends StatefulWidget {
  final DateTime initialDate;
  final DateTime minDate;
  final DateTime maxDate;
  final bool isArabic;

  const _GlassCalendarSheet({
    required this.initialDate,
    required this.minDate,
    required this.maxDate,
    required this.isArabic,
  });

  @override
  State<_GlassCalendarSheet> createState() => _GlassCalendarSheetState();
}

class _GlassCalendarSheetState extends State<_GlassCalendarSheet> {
  late int _year;
  late int _month;

  static const _monthsEn = [
    'January', 'February', 'March', 'April', 'May', 'June',
    'July', 'August', 'September', 'October', 'November', 'December',
  ];
  static const _monthsAr = [
    'يناير', 'فبراير', 'مارس', 'أبريل', 'مايو', 'يونيو',
    'يوليو', 'أغسطس', 'سبتمبر', 'أكتوبر', 'نوفمبر', 'ديسمبر',
  ];
  static const _daysEn = ['Su', 'Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa'];
  static const _daysAr = ['أح', 'إث', 'ثل', 'أر', 'خم', 'جم', 'سب'];

  @override
  void initState() {
    super.initState();
    _year = widget.initialDate.year;
    _month = widget.initialDate.month;
  }

  void _shiftMonth(int delta) {
    setState(() {
      _month += delta;
      if (_month < 1) {
        _month = 12;
        _year -= 1;
      } else if (_month > 12) {
        _month = 1;
        _year += 1;
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    final monthName = (widget.isArabic ? _monthsAr : _monthsEn)[_month - 1];
    final weekdays = widget.isArabic ? _daysAr : _daysEn;

    final firstOfMonth = DateTime(_year, _month, 1);
    final startOffset = firstOfMonth.weekday % 7;
    final gridStart = firstOfMonth.subtract(Duration(days: startOffset));
    final today = DateTime(DateTime.now().year, DateTime.now().month, DateTime.now().day);

    final cells = List.generate(42, (i) => gridStart.add(Duration(days: i)));

    final canGoPrev = DateTime(_year, _month).isAfter(DateTime(widget.minDate.year, widget.minDate.month));
    final canGoNext = DateTime(_year, _month).isBefore(DateTime(widget.maxDate.year, widget.maxDate.month));

    return SafeArea(
      top: false,
      child: SingleChildScrollView(
        padding: const EdgeInsets.fromLTRB(14, 0, 14, 20),
        child: BentoGlassCard(
          highlightBorder: true,
          padding: const EdgeInsets.all(18),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  IconButton(
                    tooltip: widget.isArabic ? 'الشهر السابق' : 'Previous month',
                    onPressed: canGoPrev ? () => _shiftMonth(-1) : null,
                    icon: Icon(
                      widget.isArabic ? Icons.chevron_right_rounded : Icons.chevron_left_rounded,
                      color: canGoPrev ? c.tMain : c.tSubtle.withValues(alpha: 0.4),
                    ),
                  ),
                  Text(
                    '$monthName $_year',
                    style: TextStyle(color: c.tMain, fontSize: 16, fontWeight: FontWeight.w800),
                  ),
                  IconButton(
                    tooltip: widget.isArabic ? 'الشهر التالي' : 'Next month',
                    onPressed: canGoNext ? () => _shiftMonth(1) : null,
                    icon: Icon(
                      widget.isArabic ? Icons.chevron_left_rounded : Icons.chevron_right_rounded,
                      color: canGoNext ? c.tMain : c.tSubtle.withValues(alpha: 0.4),
                    ),
                  ),
                ],
              ),
            const SizedBox(height: 8),
            Row(
              children: weekdays
                  .map(
                    (w) => Expanded(
                      child: Center(
                        child: Text(w, style: TextStyle(color: c.tSubtle, fontSize: 11, fontWeight: FontWeight.w700)),
                      ),
                    ),
                  )
                  .toList(),
            ),
            const SizedBox(height: 8),
            GridView.builder(
              shrinkWrap: true,
              physics: const NeverScrollableScrollPhysics(),
              itemCount: cells.length,
              gridDelegate: const SliverGridDelegateWithFixedCrossAxisCount(
                crossAxisCount: 7,
                mainAxisSpacing: 6,
                crossAxisSpacing: 6,
                childAspectRatio: 1.05,
              ),
              itemBuilder: (_, idx) {
                final d = cells[idx];
                final inMonth = d.month == _month;
                final disabled = d.isBefore(widget.minDate) || d.isAfter(widget.maxDate);
                final selected = d.year == widget.initialDate.year &&
                    d.month == widget.initialDate.month &&
                    d.day == widget.initialDate.day;
                final isToday = d.year == today.year && d.month == today.month && d.day == today.day;

                return GestureDetector(
                  onTap: disabled ? null : () => Navigator.pop(context, d),
                  child: Container(
                    alignment: Alignment.center,
                    decoration: BoxDecoration(
                      borderRadius: BorderRadius.circular(11),
                      gradient: selected ? LinearGradient(colors: [c.c1, c.c2, c.cw]) : null,
                      border: !selected && isToday ? Border.all(color: c.c2.withValues(alpha: 0.7)) : null,
                      color: selected ? null : Colors.white.withValues(alpha: inMonth ? 0.04 : 0.0),
                    ),
                    child: Text(
                      '${d.day}',
                      style: TextStyle(
                        color: selected
                            ? const Color(0xFF051113)
                            : disabled
                                ? c.tSubtle.withValues(alpha: 0.35)
                                : inMonth
                                    ? c.tMain
                                    : c.tSubtle.withValues(alpha: 0.55),
                        fontWeight: selected ? FontWeight.w800 : FontWeight.w600,
                        fontSize: 13,
                      ),
                    ),
                  ),
                );
              },
            ),
          ],
        ),
      ),
    ),
    );
  }
}
