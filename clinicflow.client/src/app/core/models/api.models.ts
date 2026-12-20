export interface AuthUser {
  id: string;
  email: string;
  fullName: string;
  role: 'Patient' | 'Doctor' | 'Admin' | string;
}

export interface GoogleConfig {
  enabled: boolean;
  clientId: string | null;
}

export interface Specialty {
  id: string;
  name: string;
  nameAr: string;
  slug: string;
  activeDoctorCount: number;
}

export interface ClinicPulse {
  activeDoctors: number;
  activeSpecialties: number;
  targetDate: string;
  totalSlots: number;
  bookedSlots: number;
  availableSlots: number;
  occupancyPercent: number;
  loadLevel: 'calm' | 'moderate' | 'high' | string;
}

export interface Doctor {
  id: string;
  userId: string;
  specialtyId: string;
  specialtyName: string;
  specialtyNameAr: string;
  fullName: string;
  fullNameAr: string;
  bio: string;
  bioAr: string;
  roomNumber: string;
  consultationFee: number;
  yearsExperience: number;
  rating: number;
  reviewCount: number;
  avatarUrl: string | null;
  isActive: boolean;
}

export interface DoctorScheduleDay {
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  slotMinutes: number;
  isWorkingDay: boolean;
}

export interface TimeSlot {
  startAtUtc: string;
  endAtUtc: string;
  label: string;
  isAvailable: boolean;
}

export interface Appointment {
  id: string;
  code: string;
  patientId: string;
  patientName: string;
  patientEmail: string;
  doctorId: string;
  doctorName: string;
  doctorNameAr: string;
  specialtyName: string;
  roomNumber: string;
  consultationFee: number;
  startAtUtc: string;
  endAtUtc: string;
  status: 'Pending' | 'Confirmed' | 'CheckedIn' | 'Completed' | 'Cancelled' | string;
  reason: string | null;
  checkInToken: string;
  createdAtUtc: string;
}

export interface PrescriptionInput {
  medicationName: string;
  dosage: string;
  frequency: string;
  durationDays: number;
}

export interface Prescription extends PrescriptionInput {
  id: string;
}

export interface MedicalAttachment {
  id: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  url: string;
  storageProvider: string;
  uploadedAtUtc: string;
}

export interface MedicalRecord {
  id: string;
  appointmentId: string;
  appointmentCode: string;
  patientId: string;
  patientName: string;
  doctorId: string;
  doctorName: string;
  specialtyName: string;
  diagnosis: string;
  clinicalNotes: string | null;
  bloodPressure: string | null;
  heartRateBpm: number | null;
  temperatureC: number | null;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
  prescriptions: Prescription[];
  attachments: MedicalAttachment[];
}

export interface NotificationItem {
  id: string;
  eventType: string;
  title: string;
  titleAr: string;
  body: string;
  bodyAr: string;
  isRead: boolean;
  createdAtUtc: string;
}

export interface AdminAnalytics {
  totalBookings: number;
  activeBookings: number;
  checkedInCount: number;
  activeDoctors: number;
  specialtiesCount: number;
  estimatedRevenue: number;
  outboxPending: number;
  bySpecialty: { specialty: string; count: number }[];
}

export interface HealthStatus {
  status: string;
  database: string;
  redis: string;
  timestampUtc: string;
}
