import { Injectable, signal } from '@angular/core';

export type Lang = 'en' | 'ar';

const STORAGE_KEY = 'clinicflow_lang';

const DICTIONARY: Record<string, { en: string; ar: string }> = {
  brandTag: { en: 'Smart Clinical Care', ar: 'رعاية طبية ذكية' },
  signIn: { en: 'Sign In', ar: 'تسجيل الدخول' },
  signOut: { en: 'Sign Out', ar: 'تسجيل الخروج' },
  navHome: { en: 'Portal', ar: 'الرئيسية' },
  navDoctors: { en: 'Doctors', ar: 'الأطباء' },
  navVault: { en: 'Visits & Vault', ar: 'مواعيدي وسجلي' },
  navDoctor: { en: 'Doctor Console', ar: 'لوحة الطبيب' },
  navAdmin: { en: 'Admin', ar: 'الإدارة' },
  heroBadge: { en: 'LIVE CLINIC TELEMETRY', ar: 'متابعة العيادة المباشرة' },
  heroTitleStart: { en: 'Precision healthcare,', ar: 'رعاية طبية دقيقة،' },
  heroTitleGrad: { en: 'calm care.', ar: 'بهدوء وراحة.' },
  heroSub: {
    en: 'Book verified specialists in seconds, receive instant QR check-in passes, and access your medical records.',
    ar: 'احجز مع نخبة الأطباء خلال ثوانٍ، واستلم بطاقة حضور QR فورية، وتابع سجلك الصحي.'
  },
  bookNow: { en: 'Book Appointment', ar: 'احجز موعداً الآن' },
  exploreDoctors: { en: 'Explore Specialists', ar: 'تصفح الأطباء' },
  occupancy: { en: 'Available Capacity', ar: 'السعة المتاحة' },
  liveHeartbeat: { en: 'Live Pulse & Slot Engine', ar: 'محرك المواعيد الحي' },
  allSpecialties: { en: 'All Specialties', ar: 'كل التخصصات' },
  searchDoctors: { en: 'Search doctor or specialty...', ar: 'ابحث عن طبيب أو تخصص...' },
  selectDoctor: { en: 'Select a Doctor', ar: 'اختر الطبيب' },
  pickDate: { en: 'Choose Date', ar: 'اختر التاريخ' },
  todayLabel: { en: 'Today', ar: 'اليوم' },
  tomorrowLabel: { en: 'Tomorrow', ar: 'غداً' },
  nextWorkdayLabel: { en: 'Next Workday', ar: 'أقرب يوم عمل' },
  availableSlots: { en: 'Available 30-Min Slots', ar: 'الأوقات المتاحة (30 دقيقة)' },
  visitReason: { en: 'Visit Reason (optional)', ar: 'سبب الزيارة (اختياري)' },
  confirmBooking: { en: 'Confirm Instant Booking', ar: 'تأكيد الحجز الفوري' },
  signInToBook: { en: 'Sign In to Book', ar: 'سجّل الدخول للحجز' },
  noSlots: { en: 'No open slots on this day (try a weekday Sun–Thu).', ar: 'لا توجد أوقات متاحة في هذا اليوم (جرّب أيام العمل).' },
  qrPassTitle: { en: 'Holographic Check-In Pass', ar: 'بطاقة الحضور الإلكترونية' },
  myAppointments: { en: 'My Appointments', ar: 'مواعيدي' },
  medicalVault: { en: 'Medical Records', ar: 'السجل الصحي' },
  reviewRecord: { en: 'Review Record', ar: 'مراجعة السجل' },
  openImage: { en: 'Open Image', ar: 'فتح الصورة' },
  openFullSize: { en: 'Open in New Tab', ar: 'فتح بالحجم الكامل' },
  closeModal: { en: 'Close', ar: 'إغلاق' },
  notifications: { en: 'Notifications (Outbox)', ar: 'الإشعارات' },
  markAllRead: { en: 'Mark all read', ar: 'تحديد الكل كمقروء' },
  cancelVisit: { en: 'Cancel', ar: 'إلغاء' },
  noAppointments: { en: 'No appointments booked yet.', ar: 'لا توجد مواعيد محجوزة بعد.' },
  noRecords: { en: 'No medical records uploaded yet.', ar: 'لا توجد سجلات طبية بعد.' },
  prescriptions: { en: 'Digital Prescriptions', ar: 'الوصفات الرقمية' },
  attachments: { en: 'Lab Reports & Scans', ar: 'التحاليل والأشعة' },
  vitals: { en: 'Vitals', ar: 'العلامات الحيوية' },
  bpLabel: { en: 'BP', ar: 'الضغط' },
  hrLabel: { en: 'HR', ar: 'النبض' },
  tempLabel: { en: 'Temp', ar: 'الحرارة' },
  daysUnit: { en: 'days', ar: 'أيام' },
  authTitle: { en: 'Access ClinicFlow', ar: 'الدخول إلى ClinicFlow' },
  authSub: {
    en: 'Book appointments, access your medical vault, or manage clinic operations.',
    ar: 'احجز مواعيدك، تابع سجلك الطبي، أو أدِر عمليات العيادة بكل سهولة.'
  },
  registerTab: { en: 'Create Account', ar: 'حساب جديد' },
  loginTab: { en: 'Sign In', ar: 'تسجيل الدخول' },
  fullName: { en: 'Full Name', ar: 'الاسم الكامل' },
  email: { en: 'Email Address', ar: 'البريد الإلكتروني' },
  password: { en: 'Password', ar: 'كلمة المرور' },
  orDivider: { en: 'OR', ar: 'أو' },
  continueWithGoogle: { en: 'Continue with Google', ar: 'المتابعة بحساب Google' },
  googleSetupHint: {
    en: 'Google Sign-In is not enabled on this server yet. You can sign in or register using your email and password above.',
    ar: 'تسجيل الدخول بحساب Google غير مفعّل حالياً على هذا الخادم. يمكنك الدخول أو إنشاء حساب بالبريد الإلكتروني وكلمة المرور أعلاه.'
  },
  devQuickFill: { en: 'Demo Accounts — Instant Role Preview', ar: 'حسابات تجريبية — معاينة فورية للأدوار' },
  demoPatient: { en: 'Patient (Omar)', ar: 'مريض (عمر)' },
  demoDoctor: { en: 'Doctor Portal (Shared)', ar: 'بوابة الأطباء (دخول موحّد)' },
  demoAdmin: { en: 'Admin (Director)', ar: 'مدير العيادة' },
  doctorQueueTitle: { en: 'Doctor Consultation Queue', ar: 'قائمة انتظار الطبيب' },
  chooseDoctorTitle: { en: 'Select Your Doctor Profile', ar: 'اختر الطبيب للمتابعة' },
  chooseDoctorSub: {
    en: 'Unified clinic doctor login — select your doctor profile below to continue to your queue and weekly schedule.',
    ar: 'بوابة موحّدة لأطباء العيادة من حساب واحد — اختر ملف الطبيب للمتابعة إلى قائمة الانتظار وجدول الدوام.'
  },
  continueAsDoctor: { en: 'Continue to Queue', ar: 'متابعة لقائمة الانتظار' },
  switchDoctor: { en: 'Switch Doctor', ar: 'تغيير الطبيب' },
  activeDoctorLabel: { en: 'Active Doctor', ar: 'الطبيب النشط' },
  searchDoctorPortal: { en: 'Search doctor or specialty...', ar: 'ابحث باسم الطبيب أو التخصص...' },
  weeklySchedule: { en: 'Weekly Schedule', ar: 'جدول الدوام الأسبوعي' },
  saveSchedule: { en: 'Save Weekly Schedule', ar: 'حفظ الجدول الأسبوعي' },
  consultationForm: { en: 'Active Consultation & Medical Record', ar: 'الكشف النشط والسجل الطبي' },
  diagnosis: { en: 'Diagnosis', ar: 'التشخيص' },
  clinicalNotes: { en: 'Clinical Notes', ar: 'ملاحظات الطبيب' },
  addRx: { en: '+ Add Medication', ar: '+ إضافة دواء' },
  medPlaceholder: { en: 'Medication', ar: 'اسم الدواء' },
  dosagePlaceholder: { en: '500mg', ar: 'الجرعة' },
  freqPlaceholder: { en: '2x daily', ar: 'التكرار' },
  daysPlaceholder: { en: 'Days', ar: 'الأيام' },
  generalConsult: { en: 'General consultation', ar: 'استشارة عامة' },
  confirmAction: { en: 'Confirm', ar: 'تأكيد' },
  checkInAction: { en: 'Check In', ar: 'تسجيل حضور' },
  completeAction: { en: 'Complete', ar: 'إتمام الكشف' },
  openDay: { en: 'Open', ar: 'مفتوح' },
  offDay: { en: 'Off', ar: 'عطلة' },
  saveRecord: { en: 'Save Medical Record', ar: 'حفظ السجل الطبي' },
  updateRecord: { en: 'Update Medical Record', ar: 'حفظ التعديلات على السجل' },
  editingRecordBadge: { en: 'Editing Existing Record', ar: 'تعديل سجل طبي موجود' },
  hasRecordBadge: { en: 'Record Saved', ar: 'يوجد سجل طبي' },
  editRecordAction: { en: 'Edit Record', ar: 'تعديل السجل' },
  savedRecordsTitle: { en: 'Patient Medical Records', ar: 'السجلات الطبية للمرضى' },
  searchRecords: { en: 'Search code, patient, or diagnosis...', ar: 'ابحث بالكود أو المريض أو التشخيص...' },
  noSavedRecords: { en: 'No medical records added for this doctor yet.', ar: 'لم تتم إضافة سجلات طبية لهذا الطبيب بعد.' },
  lastUpdated: { en: 'Updated', ar: 'آخر تحديث' },
  removeRx: { en: 'Remove', ar: 'حذف' },
  deleteAttachment: { en: 'Delete', ar: 'حذف' },
  uploadAttachment: { en: 'Attach Image / Lab Report', ar: 'إرفاق صورة أو تقرير طبي' },
  chooseImageBtn: { en: 'Choose Image or PDF', ar: 'اختر صورة أو ملف PDF' },
  uploadingFile: { en: 'Uploading file...', ar: 'جاري رفع الملف...' },
  uploadHint: { en: 'PNG, JPG, WebP, or PDF up to 10 MB', ar: 'PNG أو JPG أو WebP أو PDF حتى 10 ميجا' },
  adminTitle: { en: 'Admin Operations & Telemetry', ar: 'لوحة الإدارة والمراقبة' },
  manageDirectory: { en: 'Doctors & Specialties', ar: 'الأطباء والتخصصات' },
  totalActiveBookings: { en: 'Total / Active Bookings', ar: 'إجمالي / الحجوزات النشطة' },
  activeDoctors: { en: 'Active Doctors', ar: 'الأطباء النشطون' },
  estRevenue: { en: 'Estimated Revenue', ar: 'الإيرادات المتوقعة' },
  outboxPending: { en: 'Outbox Pending', ar: 'إشعارات بالانتظار' },
  demandBySpecialty: { en: 'Demand by Specialty', ar: 'الطلب حسب التخصص' },
  allAppointments: { en: 'All Clinic Appointments', ar: 'جميع مواعيد العيادة' },
  searchAppointments: { en: 'Search code, patient, doctor...', ar: 'ابحث بالكود أو المريض أو الطبيب...' },
  colCode: { en: 'Code', ar: 'الكود' },
  colPatient: { en: 'Patient', ar: 'المريض' },
  colDoctor: { en: 'Doctor', ar: 'الطبيب' },
  colTime: { en: 'Time', ar: 'الموعد' },
  colStatus: { en: 'Status', ar: 'الحالة' },
  checkInDesk: { en: 'Reception QR / Code Check-In', ar: 'مكتب تسجيل الحضور بالكود' },
  checkInBtn: { en: 'Check In Patient', ar: 'تسجيل حضور المريض' },
  createSpecialty: { en: 'Add Specialty', ar: 'إضافة تخصص' },
  createDoctor: { en: 'Add Doctor', ar: 'إضافة طبيب' },
  specNameEn: { en: 'Specialty (EN)', ar: 'اسم التخصص (إنجليزي)' },
  specNameAr: { en: 'Specialty (AR)', ar: 'اسم التخصص (عربي)' },
  specSlugLabel: { en: 'Slug (e.g. orthopedics)', ar: 'المعرّف المختصر (slug)' },
  docNameEn: { en: 'Doctor Name (EN)', ar: 'اسم الطبيب (إنجليزي)' },
  docNameAr: { en: 'Doctor Name (AR)', ar: 'اسم الطبيب (عربي)' },
  docBioEn: { en: 'Doctor Bio (EN)', ar: 'الوصف الطبي (إنجليزي)' },
  docBioAr: { en: 'Doctor Bio (AR)', ar: 'الوصف الطبي (عربي)' },
  docRoomLabel: { en: 'Room (e.g. Room 210)', ar: 'الغرفة' },
  docFeeLabel: { en: 'Fee ($)', ar: 'سعر الكشف' },
  doctorsDirList: { en: 'Registered Doctors', ar: 'قائمة الأطباء المسجلين' },
  uploadAvatar: { en: 'Upload Photo', ar: 'رفع صورة' },
  changeAvatar: { en: 'Change Photo', ar: 'تغيير الصورة' },
  deleteAvatar: { en: 'Delete Photo', ar: 'حذف الصورة' },
  activateBtn: { en: 'Activate', ar: 'تفعيل' },
  deactivateBtn: { en: 'Deactivate', ar: 'تعطيل' },
  activeStatus: { en: 'Active', ar: 'نشط' },
  inactiveStatus: { en: 'Inactive', ar: 'معطل' },
  loading: { en: 'Loading...', ar: 'جاري التحميل...' },
  yearsExp: { en: 'yrs exp', ar: 'سنة خبرة' },
  fee: { en: 'Fee', ar: 'الكشف' },
  fullNamePlaceholder: { en: 'Omar Khaled', ar: 'عمر خالد' },
  bpPlaceholder: { en: 'BP (e.g. 120/80)', ar: 'الضغط (مثال 120/80)' },
  hrPlaceholder: { en: 'HR (bpm)', ar: 'النبض (نبضة/د)' },
  tempPlaceholder: { en: 'Temp (°C)', ar: 'الحرارة (°م)' },
  bpmUnit: { en: 'bpm', ar: 'نبضة/د' },
  tempUnit: { en: '°C', ar: '°م' },
  selectPlaceholder: { en: 'Select...', ar: 'اختر...' }
};

const STATUS_AR: Record<string, string> = {
  Pending: 'قيد الانتظار',
  Confirmed: 'مؤكد',
  CheckedIn: 'تم الحضور',
  Completed: 'مكتمل',
  Cancelled: 'ملغي',
  NoShow: 'لم يحضر'
};

const DAY_NAMES_EN = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const DAY_NAMES_AR = ['الأحد', 'الاثنين', 'الثلاثاء', 'الأربعاء', 'الخميس', 'الجمعة', 'السبت'];

@Injectable({ providedIn: 'root' })
export class I18nService {
  readonly lang = signal<Lang>(this.readInitialLang());

  constructor() {
    this.applyDocumentDirection(this.lang());
  }

  toggle(): void {
    const next: Lang = this.lang() === 'en' ? 'ar' : 'en';
    this.lang.set(next);
    try {
      localStorage.setItem(STORAGE_KEY, next);
    } catch {
      // Ignore storage failures
    }
    this.applyDocumentDirection(next);
  }

  t(key: string): string {
    const entry = DICTIONARY[key];
    if (!entry) return key;
    return entry[this.lang()];
  }

  statusLabel(status: string): string {
    if (!this.isArabic()) {
      if (status === 'CheckedIn') return 'Checked In';
      if (status === 'NoShow') return 'No Show';
      return status;
    }
    return STATUS_AR[status] ?? status;
  }

  dayName(dayOfWeek: number): string {
    const list = this.isArabic() ? DAY_NAMES_AR : DAY_NAMES_EN;
    return list[dayOfWeek] ?? `${dayOfWeek}`;
  }

  formatRoom(room: string): string {
    const normalized = this.toEnglishDigits(room);
    if (!this.isArabic()) return normalized;
    return normalized.replace(/^Room\s+/i, 'غرفة ');
  }

  formatSlot(label: string): string {
    const normalized = this.toEnglishDigits(label);
    if (!this.isArabic()) return normalized;
    return normalized.replace(/AM/g, 'ص').replace(/PM/g, 'م');
  }

  toEnglishDigits(value: string | number | null | undefined): string {
    if (value === null || value === undefined) return '';
    return String(value)
      .replace(/[\u0660-\u0669]/g, (d) => String(d.charCodeAt(0) - 0x0660))
      .replace(/[\u06F0-\u06F9]/g, (d) => String(d.charCodeAt(0) - 0x06f0))
      .replace(/\u066B/g, '.')
      .replace(/\u066C/g, '');
  }

  roleLabel(role: string): string {
    if (!this.isArabic()) return role;
    if (role === 'Admin') return 'مدير';
    if (role === 'Doctor') return 'طبيب';
    if (role === 'Patient') return 'مريض';
    return role;
  }

  formatDate(value: string | Date | null | undefined, style: 'short' | 'datetime' = 'datetime'): string {
    if (!value) return '--';
    const date = value instanceof Date ? value : new Date(value);
    if (Number.isNaN(date.getTime())) return this.toEnglishDigits(String(value));
    const locale = this.isArabic() ? 'ar-EG-u-nu-latn' : 'en-US';
    const opts: Intl.DateTimeFormatOptions =
      style === 'short'
        ? { month: 'short', day: 'numeric', year: 'numeric', numberingSystem: 'latn' }
        : { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit', numberingSystem: 'latn' };
    return this.toEnglishDigits(new Intl.DateTimeFormat(locale, opts).format(date));
  }

  isArabic(): boolean {
    return this.lang() === 'ar';
  }

  private readInitialLang(): Lang {
    try {
      const saved = localStorage.getItem(STORAGE_KEY);
      return saved === 'ar' ? 'ar' : 'en';
    } catch {
      return 'en';
    }
  }

  private applyDocumentDirection(lang: Lang): void {
    if (typeof document === 'undefined') return;
    document.documentElement.lang = lang === 'ar' ? 'ar-u-nu-latn' : 'en';
    document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr';
    document.title = lang === 'ar' ? 'ClinicFlow — رعاية طبية ذكية' : 'ClinicFlow — Smart Clinical Care';
  }
}
