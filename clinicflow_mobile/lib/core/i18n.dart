class AppI18n {
  final bool isAr;
  const AppI18n(this.isAr);

  String t(String key) => _dict[key]?[isAr ? 1 : 0] ?? key;

  String status(String raw) {
    if (!isAr) return raw;
    return switch (raw) {
      'Pending' => 'قيد الانتظار',
      'Confirmed' => 'مؤكد',
      'CheckedIn' => 'تم الحضور',
      'Completed' => 'مكتمل',
      'Cancelled' => 'ملغي',
      'NoShow' => 'لم يحضر',
      _ => raw,
    };
  }

  String room(String raw) {
    if (!isAr) return raw;
    return raw.replaceFirst(RegExp(r'^Room\s+', caseSensitive: false), 'غرفة ');
  }

  String slotLabel(String raw) {
    if (!isAr) return raw;
    return raw.replaceAll('AM', 'ص').replaceAll('PM', 'م');
  }

  static const Map<String, List<String>> _dict = {
    'brandSub': ['Smart Clinical Care', 'رعاية طبية ذكية'],
    'navHome': ['Home', 'الرئيسية'],
    'navBook': ['Book', 'حجز'],
    'navVisits': ['Visits', 'مواعيدي'],
    'navVault': ['Vault', 'سجلي'],
    'welcomeBack': ['Welcome back,', 'أهلاً بك،'],
    'guestGreeting': ['Precision healthcare,', 'رعاية طبية دقيقة،'],
    'calmCare': ['calm care.', 'بهدوء وراحة.'],
    'nextVisitQr': ['Next Visit QR Pass', 'بطاقة حضور موعدك القادم'],
    'noUpcomingVisit': ['No upcoming appointments yet.', 'لا توجد مواعيد قادمة بعد.'],
    'bookFirstVisit': ['Book an Appointment', 'احجز موعدك الآن'],
    'quickActions': ['Quick Actions', 'إجراءات سريعة'],
    'topSpecialists': ['Active Specialists', 'نخبة الأطباء'],
    'livePulse': ['Live Pulse & Slot Engine', 'محرك المواعيد الحي'],
    'occupancy': ['Available Capacity', 'السعة المتاحة'],
    'activeSpecialistsCount': ['Active Specialists', 'أطباء متاحين'],
    'specialtiesCount': ['Specialties', 'تخصصات'],
    'signIn': ['Sign In', 'تسجيل الدخول'],
    'createAccount': ['Create Account', 'حساب جديد'],
    'signOut': ['Sign Out', 'خروج'],
    'fullName': ['Full Name', 'الاسم الكامل'],
    'email': ['Email Address', 'البريد الإلكتروني'],
    'password': ['Password', 'كلمة المرور'],
    'demoAccounts': ['Demo Accounts — Instant Role Preview', 'حسابات تجريبية — معاينة فورية'],
    'demoPatient': ['Patient (Omar)', 'مريض (عمر)'],
    'demoSara': ['Patient (Sara)', 'مريضة (سارة)'],
    'allSpecialties': ['All', 'الكل'],
    'searchDoctors': ['Search doctor or specialty...', 'ابحث عن طبيب أو تخصص...'],
    'chooseDate': ['Appointment Date', 'تاريخ الموعد'],
    'today': ['Today', 'اليوم'],
    'tomorrow': ['Tomorrow', 'غداً'],
    'nextWorkday': ['Next Workday', 'أقرب يوم عمل'],
    'availableSlots': ['Available 30-Min Slots', 'الأوقات المتاحة (30 دقيقة)'],
    'noSlots': ['No open slots on this day (try Sun–Thu).', 'لا توجد أوقات متاحة في هذا اليوم.'],
    'noDoctors': ['No doctors match your search.', 'لا يوجد أطباء مطابقون لبحثك.'],
    'bpLabel': ['BP', 'الضغط'],
    'hrLabel': ['HR', 'النبض'],
    'tempLabel': ['Temp', 'الحرارة'],
    'roleWebNotice': [
      'This mobile app is designed for Patients. Doctors & Admins can manage queues and operations on the Web Portal.',
      'تطبيق الجوال مخصص للمرضى. يمكن للأطباء والإدارة استخدام بوابة الويب لإدارة المواعيد والعمليات.'
    ],
    'signInToViewVisits': ['Sign in to view your visits & QR passes', 'سجّل دخولك لعرض مواعيدك وتذاكر QR'],
    'confirmCancelTitle': ['Cancel Appointment?', 'إلغاء الموعد؟'],
    'confirmCancelMsg': ['Are you sure you want to cancel this appointment?', 'هل أنت متأكد من إلغاء هذا الموعد؟'],
    'confirmYes': ['Yes, Cancel', 'نعم، إلغاء'],
    'confirmNo': ['Keep Visit', 'إبقاء الموعد'],
    'imageLoadError': ['Could not load attachment preview.', 'تعذر تحميل معاينة المرفق.'],
    'reasonHint': ['Visit reason (optional)', 'سبب الزيارة (اختياري)'],
    'confirmBooking': ['Confirm Instant Booking', 'تأكيد الحجز الفوري'],
    'signInToBook': ['Sign In to Book', 'سجّل الدخول للحجز'],
    'bookingConfirmed': ['Booking Confirmed!', 'تم تأكيد الحجز!'],
    'myVisits': ['My Appointments', 'مواعيدي'],
    'notifications': ['Notifications', 'الإشعارات'],
    'markAllRead': ['Mark all read', 'قراءة الكل'],
    'cancelVisit': ['Cancel Visit', 'إلغاء الموعد'],
    'visitDetails': ['Appointment & QR Pass', 'تفاصيل الموعد ورمز الحضور'],
    'medicalVault': ['Medical Records', 'السجل الصحي'],
    'reviewRecord': ['Review Record', 'مراجعة السجل'],
    'prescriptions': ['Digital Prescriptions', 'الوصفات الرقمية'],
    'attachments': ['Lab Reports & Scans', 'التحاليل والأشعة'],
    'noRecords': ['No medical records uploaded yet.', 'لا توجد سجلات طبية بعد.'],
    'noVisits': ['No appointments booked yet.', 'لا توجد مواعيد محجوزة بعد.'],
    'yrsExp': ['yrs exp', 'سنة خبرة'],
    'days': ['days', 'أيام'],
    'retry': ['Retry', 'إعادة المحاولة'],
    'continueWithGoogle': ['Continue with Google', 'المتابعة باستخدام جوجل'],
    'orDivider': ['OR', 'أو'],
    'googleMissingToken': ['Google did not return an ID token.', 'لم يُرجع جوجل رمز التحقق.'],
    'googleNotConfigured': ['Google Sign-In is not configured on the server.', 'تسجيل الدخول بجوجل غير مفعّل في السيرفر.'],
    'googleSignInFailed': ['Google Sign-In failed. Please try again.', 'تعذّر تسجيل الدخول عبر جوجل. حاول مرة أخرى.'],
    'googleLoadFailed': ['Unable to load Google Sign-In. Check your connection and try again.', 'تعذّر تحميل تسجيل الدخول بجوجل. تحقق من الاتصال وحاول مجدداً.'],
  };
}
