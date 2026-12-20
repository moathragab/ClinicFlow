class AuthUser {
  final String id;
  final String email;
  final String fullName;
  final String role;

  const AuthUser({
    required this.id,
    required this.email,
    required this.fullName,
    required this.role,
  });

  factory AuthUser.fromJson(Map<String, dynamic> json) => AuthUser(
        id: json['id']?.toString() ?? '',
        email: json['email']?.toString() ?? '',
        fullName: json['fullName']?.toString() ?? '',
        role: json['role']?.toString() ?? 'Patient',
      );
}

class SpecialtyItem {
  final String id;
  final String name;
  final String nameAr;
  final String slug;
  final int activeDoctorCount;

  const SpecialtyItem({
    required this.id,
    required this.name,
    required this.nameAr,
    required this.slug,
    required this.activeDoctorCount,
  });

  factory SpecialtyItem.fromJson(Map<String, dynamic> json) => SpecialtyItem(
        id: json['id']?.toString() ?? '',
        name: json['name']?.toString() ?? '',
        nameAr: json['nameAr']?.toString() ?? '',
        slug: json['slug']?.toString() ?? '',
        activeDoctorCount: (json['activeDoctorCount'] as num?)?.toInt() ?? 0,
      );
}

class ClinicPulseItem {
  final int activeDoctors;
  final int activeSpecialties;
  final String targetDate;
  final int totalSlots;
  final int bookedSlots;
  final int availableSlots;
  final int occupancyPercent;
  final String loadLevel;

  const ClinicPulseItem({
    required this.activeDoctors,
    required this.activeSpecialties,
    required this.targetDate,
    required this.totalSlots,
    required this.bookedSlots,
    required this.availableSlots,
    required this.occupancyPercent,
    required this.loadLevel,
  });

  factory ClinicPulseItem.fromJson(Map<String, dynamic> json) => ClinicPulseItem(
        activeDoctors: (json['activeDoctors'] as num?)?.toInt() ?? 0,
        activeSpecialties: (json['activeSpecialties'] as num?)?.toInt() ?? 0,
        targetDate: json['targetDate']?.toString() ?? '',
        totalSlots: (json['totalSlots'] as num?)?.toInt() ?? 0,
        bookedSlots: (json['bookedSlots'] as num?)?.toInt() ?? 0,
        availableSlots: (json['availableSlots'] as num?)?.toInt() ?? 0,
        occupancyPercent: (json['occupancyPercent'] as num?)?.toInt() ?? 0,
        loadLevel: json['loadLevel']?.toString() ?? 'calm',
      );
}

class DoctorItem {
  final String id;
  final String userId;
  final String specialtyId;
  final String specialtyName;
  final String specialtyNameAr;
  final String fullName;
  final String fullNameAr;
  final String bio;
  final String bioAr;
  final String roomNumber;
  final double consultationFee;
  final int yearsExperience;
  final double rating;
  final int reviewCount;
  final String? avatarUrl;

  const DoctorItem({
    required this.id,
    required this.userId,
    required this.specialtyId,
    required this.specialtyName,
    required this.specialtyNameAr,
    required this.fullName,
    required this.fullNameAr,
    required this.bio,
    required this.bioAr,
    required this.roomNumber,
    required this.consultationFee,
    required this.yearsExperience,
    required this.rating,
    required this.reviewCount,
    this.avatarUrl,
  });

  factory DoctorItem.fromJson(Map<String, dynamic> json) => DoctorItem(
        id: json['id']?.toString() ?? '',
        userId: json['userId']?.toString() ?? '',
        specialtyId: json['specialtyId']?.toString() ?? '',
        specialtyName: json['specialtyName']?.toString() ?? '',
        specialtyNameAr: json['specialtyNameAr']?.toString() ?? '',
        fullName: json['fullName']?.toString() ?? '',
        fullNameAr: json['fullNameAr']?.toString() ?? '',
        bio: json['bio']?.toString() ?? '',
        bioAr: json['bioAr']?.toString() ?? '',
        roomNumber: json['roomNumber']?.toString() ?? '',
        consultationFee: (json['consultationFee'] as num?)?.toDouble() ?? 0,
        yearsExperience: (json['yearsExperience'] as num?)?.toInt() ?? 0,
        rating: (json['rating'] as num?)?.toDouble() ?? 4.9,
        reviewCount: (json['reviewCount'] as num?)?.toInt() ?? 0,
        avatarUrl: json['avatarUrl']?.toString(),
      );
}

class TimeSlotItem {
  final String startAtUtc;
  final String endAtUtc;
  final String label;
  final bool isAvailable;

  const TimeSlotItem({
    required this.startAtUtc,
    required this.endAtUtc,
    required this.label,
    required this.isAvailable,
  });

  factory TimeSlotItem.fromJson(Map<String, dynamic> json) => TimeSlotItem(
        startAtUtc: json['startAtUtc']?.toString() ?? '',
        endAtUtc: json['endAtUtc']?.toString() ?? '',
        label: json['label']?.toString() ?? '',
        isAvailable: json['isAvailable'] == true,
      );
}

class AppointmentItem {
  final String id;
  final String code;
  final String patientName;
  final String doctorId;
  final String doctorName;
  final String doctorNameAr;
  final String specialtyName;
  final String roomNumber;
  final double consultationFee;
  final DateTime startAtUtc;
  final DateTime endAtUtc;
  final String status;
  final String? reason;
  final String checkInToken;

  const AppointmentItem({
    required this.id,
    required this.code,
    required this.patientName,
    required this.doctorId,
    required this.doctorName,
    required this.doctorNameAr,
    required this.specialtyName,
    required this.roomNumber,
    required this.consultationFee,
    required this.startAtUtc,
    required this.endAtUtc,
    required this.status,
    this.reason,
    required this.checkInToken,
  });

  factory AppointmentItem.fromJson(Map<String, dynamic> json) => AppointmentItem(
        id: json['id']?.toString() ?? '',
        code: json['code']?.toString() ?? '',
        patientName: json['patientName']?.toString() ?? '',
        doctorId: json['doctorId']?.toString() ?? '',
        doctorName: json['doctorName']?.toString() ?? '',
        doctorNameAr: json['doctorNameAr']?.toString() ?? '',
        specialtyName: json['specialtyName']?.toString() ?? '',
        roomNumber: json['roomNumber']?.toString() ?? '',
        consultationFee: (json['consultationFee'] as num?)?.toDouble() ?? 0,
        startAtUtc: DateTime.tryParse(json['startAtUtc']?.toString() ?? '') ?? DateTime.now(),
        endAtUtc: DateTime.tryParse(json['endAtUtc']?.toString() ?? '') ?? DateTime.now(),
        status: json['status']?.toString() ?? 'Confirmed',
        reason: json['reason']?.toString(),
        checkInToken: json['checkInToken']?.toString() ?? '',
      );
}

class PrescriptionItem {
  final String id;
  final String medicationName;
  final String dosage;
  final String frequency;
  final int durationDays;

  const PrescriptionItem({
    required this.id,
    required this.medicationName,
    required this.dosage,
    required this.frequency,
    required this.durationDays,
  });

  factory PrescriptionItem.fromJson(Map<String, dynamic> json) => PrescriptionItem(
        id: json['id']?.toString() ?? '',
        medicationName: json['medicationName']?.toString() ?? '',
        dosage: json['dosage']?.toString() ?? '',
        frequency: json['frequency']?.toString() ?? '',
        durationDays: (json['durationDays'] as num?)?.toInt() ?? 1,
      );
}

class MedicalAttachmentItem {
  final String id;
  final String fileName;
  final String contentType;
  final int sizeBytes;
  final String url;
  final String storageProvider;

  const MedicalAttachmentItem({
    required this.id,
    required this.fileName,
    required this.contentType,
    required this.sizeBytes,
    required this.url,
    required this.storageProvider,
  });

  factory MedicalAttachmentItem.fromJson(Map<String, dynamic> json) => MedicalAttachmentItem(
        id: json['id']?.toString() ?? '',
        fileName: json['fileName']?.toString() ?? '',
        contentType: json['contentType']?.toString() ?? '',
        sizeBytes: (json['sizeBytes'] as num?)?.toInt() ?? 0,
        url: json['url']?.toString() ?? '',
        storageProvider: json['storageProvider']?.toString() ?? 'Cloudinary',
      );
}

class MedicalRecordItem {
  final String id;
  final String appointmentCode;
  final String doctorName;
  final String specialtyName;
  final String diagnosis;
  final String? clinicalNotes;
  final String? bloodPressure;
  final int? heartRateBpm;
  final double? temperatureC;
  final DateTime createdAtUtc;
  final List<PrescriptionItem> prescriptions;
  final List<MedicalAttachmentItem> attachments;

  const MedicalRecordItem({
    required this.id,
    required this.appointmentCode,
    required this.doctorName,
    required this.specialtyName,
    required this.diagnosis,
    this.clinicalNotes,
    this.bloodPressure,
    this.heartRateBpm,
    this.temperatureC,
    required this.createdAtUtc,
    required this.prescriptions,
    required this.attachments,
  });

  factory MedicalRecordItem.fromJson(Map<String, dynamic> json) => MedicalRecordItem(
        id: json['id']?.toString() ?? '',
        appointmentCode: json['appointmentCode']?.toString() ?? '',
        doctorName: json['doctorName']?.toString() ?? '',
        specialtyName: json['specialtyName']?.toString() ?? '',
        diagnosis: json['diagnosis']?.toString() ?? '',
        clinicalNotes: json['clinicalNotes']?.toString(),
        bloodPressure: json['bloodPressure']?.toString(),
        heartRateBpm: (json['heartRateBpm'] as num?)?.toInt(),
        temperatureC: (json['temperatureC'] as num?)?.toDouble(),
        createdAtUtc: DateTime.tryParse(json['createdAtUtc']?.toString() ?? '') ?? DateTime.now(),
        prescriptions: (json['prescriptions'] as List<dynamic>? ?? [])
            .map((e) => PrescriptionItem.fromJson(e as Map<String, dynamic>))
            .toList(),
        attachments: (json['attachments'] as List<dynamic>? ?? [])
            .map((e) => MedicalAttachmentItem.fromJson(e as Map<String, dynamic>))
            .toList(),
      );
}

class NotificationItem {
  final String id;
  final String title;
  final String titleAr;
  final String body;
  final String bodyAr;
  final bool isRead;
  final DateTime createdAtUtc;

  const NotificationItem({
    required this.id,
    required this.title,
    required this.titleAr,
    required this.body,
    required this.bodyAr,
    required this.isRead,
    required this.createdAtUtc,
  });

  NotificationItem copyWith({bool? isRead}) => NotificationItem(
        id: id,
        title: title,
        titleAr: titleAr,
        body: body,
        bodyAr: bodyAr,
        isRead: isRead ?? this.isRead,
        createdAtUtc: createdAtUtc,
      );

  factory NotificationItem.fromJson(Map<String, dynamic> json) => NotificationItem(
        id: json['id']?.toString() ?? '',
        title: json['title']?.toString() ?? '',
        titleAr: json['titleAr']?.toString() ?? '',
        body: json['body']?.toString() ?? '',
        bodyAr: json['bodyAr']?.toString() ?? '',
        isRead: json['isRead'] == true,
        createdAtUtc: DateTime.tryParse(json['createdAtUtc']?.toString() ?? '') ?? DateTime.now(),
      );
}
